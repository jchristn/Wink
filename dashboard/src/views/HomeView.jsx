import { useCallback, useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useHealth } from '../components/HealthContext';
import { useLocale } from '../i18n';
import { formatBytes, formatNumber, formatRelativeTime } from '../i18n/formatters';
import PageHeader from '../components/PageHeader';
import ActivityChart from '../components/ActivityChart';
import ExternalServicesCard from '../components/ExternalServicesCard';
import SetupGuide from '../components/SetupGuide';
import EventModal from '../components/EventModal';
import { ErrorBanner, LoadingState } from '../components/States';
import Icon from '../components/Icon';
import KpiCard from '../components/KpiCard';
import useRemote from '../hooks/useRemote';
import useInterval from '../hooks/useInterval';
import useCameras from '../hooks/useCameras';
import usePersistedState from '../hooks/usePersistedState';
import { getRange, normalizeEventBuckets, rangeToParams } from '../utils/ranges';

const REFRESH_MS = 30000;

/** What is happening at home: cameras, events, recordings, and anything that needs attention. */
function HomeView() {
  const { t, locale } = useLocale();
  const navigate = useNavigate();
  const { apiClient, serverUrl, isAdmin, can } = useAuth();
  const { health, healthError, refreshHealth } = useHealth();
  const { cameras, nameOf, reload: reloadCameras } = useCameras();
  const [rangeId, setRangeId] = usePersistedState('wink.home.range', 'day');
  const [params, setParams] = useState(() => rangeToParams(rangeId));
  const [open, setOpen] = useState(null);

  const seesEvents = can('Event', 'Read');
  const overview = useRemote(() => apiClient.getOverview(), [apiClient]);
  const summary = useRemote(() => apiClient.getEventSummary(params), [apiClient, params], { enabled: seesEvents });
  const recent = useRemote(() => apiClient.list('events', { maxResults: 6 }), [apiClient], { enabled: seesEvents });

  const { reload: reloadOverview } = overview;
  const { reload: reloadRecent } = recent;
  const refreshAll = useCallback(() => {
    setParams(rangeToParams(rangeId));
    reloadOverview();
    reloadRecent();
    reloadCameras();
    refreshHealth();
  }, [rangeId, reloadOverview, reloadRecent, reloadCameras, refreshHealth]);
  useInterval(refreshAll, REFRESH_MS);

  const changeRange = (id) => {
    setRangeId(id);
    setParams(rangeToParams(id));
  };

  const range = getRange(rangeId);
  const buckets = useMemo(() => normalizeEventBuckets(summary.data, params, range.bucketCount), [summary.data, params, range.bucketCount]);
  const o = overview.data;
  const offline = cameras.filter((c) => c.Active && c.Status === 'Offline');

  const attention = [];
  if (healthError) attention.push({ tone: 'danger', key: 'home.attention.unreachable', to: '/dashboard/server' });
  if (health && !health.FfmpegAvailable) attention.push({ tone: 'danger', key: 'home.attention.ffmpegMissing', to: '/dashboard/server' });
  offline.forEach((c) => attention.push({ tone: 'danger', key: 'home.attention.cameraOffline', params: { name: c.Name }, to: '/dashboard/cameras?status=Offline' }));
  if (o && o.EventsUnacknowledged > 0) attention.push({ tone: 'info', key: 'home.attention.unreviewed', params: { count: o.EventsUnacknowledged }, to: '/dashboard/events?acknowledged=false' });

  const value = (n) => (o ? formatNumber(n, locale) : '...');
  const review = async (event) => {
    setOpen(await apiClient.acknowledgeEvent(event.Id, !event.Acknowledged));
    reloadRecent();
    reloadOverview();
  };

  return (
    <div className="view">
      <PageHeader
        title={t('home.title')}
        summary={t('home.summary')}
        actions={
          <button type="button" className="button button-secondary" onClick={refreshAll}>
            <Icon name="refresh" />
            {t('common.refresh')}
          </button>
        }
      />
      {overview.error ? <ErrorBanner error={overview.error} onRetry={overview.reload} /> : null}
      <SetupGuide overview={o} />

      <section className="kpi-grid" aria-label={t('home.kpiLabel')}>
        <KpiCard
          icon="video"
          label={t('home.kpi.cameras')}
          value={o ? t('home.kpi.onlineOf', { online: formatNumber(o.CamerasOnline, locale), total: formatNumber(o.CamerasTotal, locale) }) : '...'}
          tone={o && o.CamerasOffline > 0 ? 'danger' : null}
          to="/dashboard/cameras"
        />
        <KpiCard icon="activity" label={t('home.kpi.events')} value={o ? value(o.EventsLast24Hours) : '...'} to="/dashboard/events" />
        <KpiCard icon="eye" label={t('home.kpi.unreviewed')} value={o ? value(o.EventsUnacknowledged) : '...'} to="/dashboard/events?acknowledged=false" />
        <KpiCard
          icon="film"
          label={t('home.kpi.recordings')}
          value={o ? value(o.RecordingsTotal) : '...'}
          sub={o && o.RecordingBytes !== null ? formatBytes(o.RecordingBytes, locale) : null}
          to="/dashboard/recordings"
        />
        {o && o.FreeBytes !== null ? <KpiCard icon="server" label={t('home.kpi.freeSpace')} value={formatBytes(o.FreeBytes, locale)} /> : null}
      </section>

      <section className="panel" aria-labelledby="attention-title">
        <div className="panel-header">
          <h2 id="attention-title" className="panel-title">
            {t('home.attention.title')}
          </h2>
        </div>
        {attention.length ? (
          <ul className="attention-list">
            {attention.map((a, i) => (
              <li key={i} className={'attention-item tone-' + a.tone}>
                <Icon name={a.tone === 'info' ? 'info' : 'alert'} />
                <span>{t(a.key, a.params)}</span>
                <button type="button" className="button button-link button-sm" onClick={() => navigate(a.to)}>
                  {t('home.attention.open')}
                </button>
              </li>
            ))}
          </ul>
        ) : (
          <p className="muted">{t('home.attention.none')}</p>
        )}
      </section>

      {seesEvents ? (
        <section className="panel" aria-labelledby="recent-title">
          <div className="panel-header">
            <h2 id="recent-title" className="panel-title">
              {t('home.recentEvents')}
            </h2>
            <Link to="/dashboard/events" className="button button-link button-sm">
              {t('home.viewAllEvents')}
            </Link>
          </div>
          {recent.error ? <ErrorBanner error={recent.error} onRetry={recent.reload} /> : null}
          {recent.loading && !recent.data ? <LoadingState compact /> : null}
          {recent.data && !recent.data.items.length ? <p className="muted">{t('home.noEvents')}</p> : null}
          <div className="event-cards">
            {((recent.data && recent.data.items) || []).map((e) => (
              <button key={e.Id} type="button" className="event-card" onClick={() => setOpen(e)}>
                {e.SnapshotUrl ? (
                  <img src={apiClient.mediaUrl(e.SnapshotUrl)} alt="" loading="lazy" />
                ) : (
                  <span className="event-card-empty">
                    <Icon name="video" size={24} />
                  </span>
                )}
                <span className="event-card-body">
                  <strong className="truncate">{nameOf(e.CameraId)}</strong>
                  <span className="muted">{t('enums.eventType.' + e.EventType) + ', ' + formatRelativeTime(e.StartUtc, locale)}</span>
                </span>
              </button>
            ))}
          </div>
        </section>
      ) : null}

      {summary.error ? <ErrorBanner error={summary.error} onRetry={summary.reload} /> : null}
      {seesEvents ? (
        <ActivityChart
          kind="events"
          title={t('home.activityTitle')}
          buckets={buckets}
          bucketMinutes={params.bucketMinutes}
          rangeId={rangeId}
          onRangeChange={changeRange}
          onRefresh={() => setParams(rangeToParams(rangeId))}
          loading={summary.loading}
          loadedAt={summary.loadedAt}
          height={280}
          onBucketClick={(b) => navigate('/dashboard/events?fromUtc=' + encodeURIComponent(b.startUtc) + '&toUtc=' + encodeURIComponent(b.endUtc))}
        />
      ) : null}

      {isAdmin ? <ExternalServicesCard serverUrl={serverUrl} /> : null}
      <EventModal event={open} cameraName={open ? nameOf(open.CameraId) : ''} onClose={() => setOpen(null)} onReview={review} />
    </div>
  );
}

export default HomeView;
