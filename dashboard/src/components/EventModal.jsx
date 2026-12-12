import { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatDuration } from '../i18n/formatters';
import Modal from './Modal';
import Icon from './Icon';
import { RecordingPlayer } from './VideoPlayer';

/** One event: snapshot, description, the recording around it, and review. */
function EventModal({ event, cameraName, onClose, onReview }) {
  const { t, locale } = useLocale();
  const { apiClient, can } = useAuth();
  const [recording, setRecording] = useState(null);
  const [playing, setPlaying] = useState(false);
  const id = event && event.Id;
  const canPlay = !!event && can('Recording', 'Read', event.CameraId);

  useEffect(() => {
    setRecording(null);
    setPlaying(false);
    if (!canPlay) return undefined;
    let live = true;
    const end = new Date(new Date(event.StartUtc).getTime() + 1000).toISOString();
    apiClient
      .list('recordings', { cameraId: event.CameraId, fromUtc: event.StartUtc, toUtc: end, maxResults: 1, ordering: 'CreatedAscending' })
      .then((p) => live && setRecording(p.items[0] || null))
      .catch(() => {});
    return () => {
      live = false;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [apiClient, id, canPlay]);

  if (!event) return null;
  const offset = recording ? Math.max(0, Math.floor((new Date(event.StartUtc) - new Date(recording.StartUtc)) / 1000) - 2) : 0;
  return (
    <Modal
      open
      onClose={onClose}
      size="lg"
      title={t('enums.eventType.' + event.EventType)}
      subtitle={cameraName + ', ' + formatDateTime(event.StartUtc, locale)}
      footer={
        <>
          {recording && !playing ? (
            <button type="button" className="button button-secondary" onClick={() => setPlaying(true)}>
              <Icon name="play" />
              {t('recordings.play')}
            </button>
          ) : null}
          {can('Event', 'Update', event.CameraId) ? (
            <button type="button" className="button button-primary" onClick={() => onReview(event)} data-autofocus>
              <Icon name="check" />
              {event.Acknowledged ? t('events.unreview') : t('events.review')}
            </button>
          ) : null}
        </>
      }
    >
      {playing && recording ? (
        <RecordingPlayer recordingId={recording.Id} startAtSeconds={offset} label={cameraName} />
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
    </Modal>
  );
}

export default EventModal;
