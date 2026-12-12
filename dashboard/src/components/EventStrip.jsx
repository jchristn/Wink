import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatRelativeTime } from '../i18n/formatters';
import EventModal from './EventModal';
import Icon from './Icon';
import { ErrorBanner, LoadingState } from './States';
import useInterval from '../hooks/useInterval';
import useRemote from '../hooks/useRemote';

const REFRESH_MS = 15000;
const ICONS = { CameraOffline: 'alert', CameraOnline: 'check', CameraDiscovered: 'plus' };

/** The latest events as pictures, of one camera or of all. */
function EventStrip({ cameraId = null, nameOf, count = 6 }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const [open, setOpen] = useState(null);
  const recent = useRemote(() => apiClient.list('events', { maxResults: count, cameraId }), [apiClient, cameraId, count]);
  useInterval(recent.reload, REFRESH_MS);
  const events = (recent.data && recent.data.items) || [];

  return (
    <section className="panel" aria-labelledby="recent-title">
      <div className="panel-header">
        <h2 id="recent-title" className="panel-title">
          {t('home.recentEvents')}
        </h2>
        <Link to={'/dashboard/events' + (cameraId ? '?cameraId=' + encodeURIComponent(cameraId) : '')} className="button button-link button-sm">
          {t('home.viewAllEvents')}
        </Link>
      </div>
      {recent.error ? <ErrorBanner error={recent.error} onRetry={recent.reload} /> : null}
      {recent.loading && !recent.data ? <LoadingState compact /> : null}
      {recent.data && !events.length ? <p className="muted">{t('home.noEvents')}</p> : null}
      <div className="event-cards">
        {events.map((e) => (
          <button key={e.Id} type="button" className="event-card" onClick={() => setOpen(e)}>
            {e.SnapshotUrl ? (
              <img src={apiClient.mediaUrl(e.SnapshotUrl)} alt="" loading="lazy" />
            ) : (
              <span className="event-card-empty">
                <Icon name={ICONS[e.EventType] || 'video'} size={22} />
              </span>
            )}
            <span className="event-card-body">
              <strong className="truncate" dir="auto">{e.Summary || t('enums.eventType.' + e.EventType)}</strong>
              <span className="muted truncate">{(cameraId ? '' : nameOf(e.CameraId) + ' · ') + formatRelativeTime(e.StartUtc, locale)}</span>
            </span>
          </button>
        ))}
      </div>
      <EventModal
        event={open}
        cameraName={open ? nameOf(open.CameraId) : ''}
        onClose={() => setOpen(null)}
        onReview={async (event) => {
          setOpen(await apiClient.acknowledgeEvent(event.Id, !event.Acknowledged));
          recent.reload();
        }}
      />
    </section>
  );
}

export default EventStrip;
