import { useCallback, useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useHealth } from '../components/HealthContext';
import { useLocale } from '../i18n';
import { formatNumber } from '../i18n/formatters';
import PageHeader from '../components/PageHeader';
import ActivityChart from '../components/ActivityChart';
import CameraTile from '../components/CameraTile';
import DiscoveryPanel from '../components/DiscoveryPanel';
import EventStrip from '../components/EventStrip';
import Icon from '../components/Icon';
import StoragePanel from '../components/StoragePanel';
import { EmptyState, ErrorBanner, LoadingState } from '../components/States';
import useCameraDialogs from '../hooks/useCameraDialogs';
import useCameras from '../hooks/useCameras';
import useDiscovery from '../hooks/useDiscovery';
import { useAutoRefreshTick } from '../context/AutoRefreshContext';
import usePersistedState from '../hooks/usePersistedState';
import useRemote from '../hooks/useRemote';
import { cameraPath } from '../routes';
import { isWaiting, sortCameras } from '../utils/cameras';
import { getRange, normalizeEventBuckets, rangeToParams } from '../utils/ranges';


/** Things that need someone, one line each. Nothing is shown when all is well. */
function Attention({ items }) {
  const { t } = useLocale();
  if (!items.length) return null;
  return (
    <section aria-label={t('home.attention.title')}>
      <ul className="attention-list">
        {items.map((a) => (
          <li key={a.key + (a.to || '')} className={'attention-item tone-' + a.tone}>
            <Icon name="alert" />
            <span>{t(a.key, a.params)}</span>
            <Link to={a.to} className="button button-link button-sm">
              {t('home.attention.open')}
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}

/** The state of the home at a glance: cameras first, then anything that needs attention, recent events, and storage. */
function HomeView() {
  const { t, locale } = useLocale();
  const navigate = useNavigate();
  const { apiClient } = useAuth();
  const { health, healthError } = useHealth();
  const { cameras, data, error, nameOf, reload: reloadCameras } = useCameras();
  const discovery = useDiscovery(reloadCameras);
  const { dialogs, setUp, add } = useCameraDialogs({ onChanged: reloadCameras });
  const [rangeId, setRangeId] = usePersistedState('wink.home.range', 'day');
  const [params, setParams] = useState(() => rangeToParams(rangeId));

  const overview = useRemote(() => apiClient.getOverview(), [apiClient]);
  const info = useRemote(() => apiClient.getServerInfo(), [apiClient]);
  const summary = useRemote(() => apiClient.getEventSummary(params), [apiClient, params]);
  const { reload: reloadOverview } = overview;
  const refresh = useCallback(() => {
    setParams(rangeToParams(rangeId));
    reloadOverview();
  }, [rangeId, reloadOverview]);
  useAutoRefreshTick(useCallback(() => {
    refresh();
    reloadCameras();
  }, [refresh, reloadCameras]));

  const range = getRange(rangeId);
  const buckets = useMemo(() => normalizeEventBuckets(summary.data, params, range.bucketCount), [summary.data, params, range.bucketCount]);
  const o = overview.data;
  const shown = sortCameras(cameras.filter((c) => c.Active));
  const ready = shown.filter((c) => !isWaiting(c)).length;
  const online = cameras.filter((c) => c.Active && c.Status === 'Online').length;

  const attention = [];
  if (healthError) attention.push({ tone: 'danger', key: 'home.attention.unreachable', to: '/dashboard/server' });
  if (health && !health.FfmpegAvailable) attention.push({ tone: 'danger', key: 'home.attention.ffmpegMissing', to: '/dashboard/server' });
  for (const c of shown) {
    if (c.DetectedHostname) attention.push({ tone: 'warning', key: 'home.attention.cameraMoved', params: { name: c.Name }, to: cameraPath(c.Id) });
  }

  return (
    <div className="view">
      <PageHeader
        title={t('home.title')}
        refresh={15}
        summary={ready ? t('home.online', { online: formatNumber(online, locale), total: formatNumber(ready, locale) }) : t('home.summary')}
        actions={
          cameras.length ? (
            <Link to="/dashboard/live" className="button button-secondary">
              <Icon name="play" />
              {t('home.watchLive')}
            </Link>
          ) : null
        }
      />
      {error ? <ErrorBanner error={error} onRetry={reloadCameras} /> : null}
      <Attention items={attention} />

      {!data && !error ? <LoadingState /> : null}
      {data && !shown.length ? (
        <>
          <DiscoveryPanel discovery={discovery} />
          {discovery.status && !discovery.status.NeedsNetwork ? (
            <section className="panel">
              <EmptyState icon="video" title={t('cameras.none')} message={discovery.searching ? t('cameras.noneSearching') : t('cameras.noneHelp')}>
                <button type="button" className="button button-secondary" onClick={add}>
                  {t('cameras.addByHand')}
                </button>
              </EmptyState>
            </section>
          ) : null}
        </>
      ) : null}
      {shown.length ? (
        <section className="camera-wall" aria-label={t('nav.cameras')}>
          {shown.map((c) => (
            <CameraTile key={c.Id} camera={c} onSetUp={setUp} />
          ))}
        </section>
      ) : null}

      {overview.error ? <ErrorBanner error={overview.error} onRetry={overview.reload} /> : null}
      <div className="home-columns">
        <EventStrip nameOf={nameOf} />
        {o ? <StoragePanel overview={o} info={info.data} /> : null}
      </div>

      {summary.error ? <ErrorBanner error={summary.error} onRetry={summary.reload} /> : null}
      {o && o.CamerasTotal > 0 ? (
        <ActivityChart
          kind="events"
          title={t('home.activityTitle')}
          buckets={buckets}
          bucketMinutes={params.bucketMinutes}
          rangeId={rangeId}
          onRangeChange={(id) => {
            setRangeId(id);
            setParams(rangeToParams(id));
          }}
          onRefresh={() => setParams(rangeToParams(rangeId))}
          loading={summary.loading}
          loadedAt={summary.loadedAt}
          height={220}
          onBucketClick={(b) => navigate('/dashboard/events?fromUtc=' + encodeURIComponent(b.startUtc) + '&toUtc=' + encodeURIComponent(b.endUtc))}
        />
      ) : null}
      {dialogs}
    </div>
  );
}

export default HomeView;
