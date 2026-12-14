import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatDuration } from '../i18n/formatters';
import Modal from './Modal';
import EventPlayer from './EventPlayer';
import Icon from './Icon';
import { footagePath } from '../routes';
import { describeError } from '../utils/errors';

// Start the video a little before the motion.
const LEAD_MS = 5000;

/** One event: its video (or picture), description, a link to the footage, and review. `onReview` may reject, and the reason is shown. */
function EventModal({ event, cameraName, onClose, onReview }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const [error, setError] = useState(null);
  const id = event && event.Id;
  useEffect(() => setError(null), [id]);

  if (!event) return null;
  const review = async () => {
    setError(null);
    // Marking an event reviewed is the last step with it, so the window closes; marking it unreviewed keeps it open.
    const done = !event.Acknowledged;
    try {
      await onReview(event);
      if (done) onClose();
    } catch (err) {
      setError(describeError(t, err));
    }
  };
  return (
    <Modal
      open
      onClose={onClose}
      size="lg"
      title={t('enums.eventType.' + event.EventType)}
      subtitle={cameraName + ', ' + formatDateTime(event.StartUtc, locale)}
      footer={
        <>
          {event.EventType === 'Motion' ? (
            <Link to={footagePath(event.CameraId, new Date(event.StartUtc).getTime() - LEAD_MS, event.Id)} className="button button-secondary" onClick={onClose}>
              <Icon name="play" />
              {t('events.watch')}
            </Link>
          ) : null}
          <button type="button" className="button button-primary" onClick={review} data-autofocus>
            <Icon name="check" />
            {event.Acknowledged ? t('events.unreview') : t('events.review')}
          </button>
        </>
      }
    >
      {event.EventType === 'Motion' ? (
        <EventPlayer key={event.Id} event={event} label={t('footage.videoOf', { name: cameraName })} pictureLabel={t('events.snapshotOf', { name: cameraName })} />
      ) : event.SnapshotUrl ? (
        <img className="event-snapshot" src={apiClient.mediaUrl(event.SnapshotUrl)} alt={t('events.snapshotOf', { name: cameraName })} />
      ) : null}
      {event.Summary ? <p className="event-summary">{event.Summary}</p> : null}
      <dl className="kv-grid">
        <div>
          <dt>{t('events.length')}</dt>
          <dd>{event.EndUtc ? formatDuration(new Date(event.EndUtc) - new Date(event.StartUtc), locale) : t('events.ongoing')}</dd>
        </div>
        <div>
          <dt>{t('events.reviewed')}</dt>
          <dd>{event.Acknowledged ? t('events.reviewedBy', { name: event.AcknowledgedBy || t('common.unknown'), time: formatDateTime(event.AcknowledgedUtc, locale) }) : t('common.notYet')}</dd>
        </div>
        {event.Message ? (
          <div className="kv-grid-wide">
            <dt>{t('events.message')}</dt>
            <dd>{event.Message}</dd>
          </div>
        ) : null}
      </dl>
      {error ? (
        <div className="inline-error" role="alert">
          {error}
        </div>
      ) : null}
    </Modal>
  );
}

export default EventModal;
