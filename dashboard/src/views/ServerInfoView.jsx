import { useAuth } from '../context/AuthContext';
import { useHealth } from '../components/HealthContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatDuration, formatNumber, formatSpan } from '../i18n/formatters';
import { useAutoRefreshTick } from '../context/AutoRefreshContext';
import PageHeader from '../components/PageHeader';
import StatusBadge from '../components/StatusBadge';
import CopyButton from '../components/CopyButton';
import Icon from '../components/Icon';
import { ErrorBanner, LoadingState } from '../components/States';
import useRemote from '../hooks/useRemote';
import ExternalServicesCard from '../components/ExternalServicesCard';
import { APP_VERSION, DISCORD_URL, REPOSITORY_URL } from '../routes';

/** Server version, features, who is signed in, and copyable URLs. */
function ServerInfoView() {
  const { t, locale } = useLocale();
  const { apiClient, serverUrl, principal } = useAuth();
  const { health, healthError, refreshHealth } = useHealth();
  const info = useRemote(() => apiClient.getServerInfo(), [apiClient]);
  useAutoRefreshTick(() => {
    refreshHealth();
    info.reload();
  });
  const i = info.data;

  const urls = [
    ['server.urls.base', serverUrl],
    ['server.urls.health', serverUrl + '/v1.0/api/health'],
    ['server.urls.openapi', serverUrl + '/openapi.json'],
    ['server.urls.swagger', serverUrl + '/swagger'],
    ['server.urls.dashboard', window.location.origin]
  ];
  const row = (label, value, wide = false) => (
    <div className={wide ? 'kv-grid-wide' : undefined}>
      <dt>{label}</dt>
      <dd>{value}</dd>
    </div>
  );
  const feature = (on) => <StatusBadge kind="custom" tone={on ? 'success' : 'neutral'} label={on ? t('common.enabled') : t('common.disabled')} />;

  return (
    <div className="view">
      <PageHeader
        title={t('server.title')}
        summary={t('server.summary')}
        actions={
          <button
            type="button"
            className="button button-secondary"
            onClick={() => {
              refreshHealth();
              info.reload();
            }}
          >
            <Icon name="refresh" />
            {t('common.refresh')}
          </button>
        }
      />
      {healthError || info.error ? <ErrorBanner error={healthError || info.error} onRetry={info.reload} /> : null}
      <div className="two-col">
        <section className="panel">
          <h2 className="panel-title">{t('server.health')}</h2>
          {!i && !info.error ? <LoadingState compact /> : null}
          {i ? (
            <dl className="kv-grid">
              {row(t('server.status'), <StatusBadge tone={health && health.Status === 'Healthy' ? 'success' : 'warning'} label={health ? t('enums.health.' + health.Status, { defaultValue: health.Status }) : t('status.checking')} />)}
              {row(t('server.version'), <span className="mono">{i.Version}</span>)}
              {row(t('server.started'), formatDateTime(i.StartedUtc, locale))}
              {row(t('server.uptime'), formatDuration(i.UptimeSeconds * 1000, locale))}
              {row(t('server.database'), t('settings.options.' + i.DatabaseType, { defaultValue: i.DatabaseType }))}
              {row(t('server.liveStreams'), formatNumber(i.LiveStreams, locale))}
              {row(t('server.system'), i.OperatingSystem, true)}
              {row(t('server.runtime'), i.Runtime, true)}
              {row(
                t('server.ffmpeg'),
                <>
                  <StatusBadge tone={i.FfmpegVersion ? 'success' : 'danger'} label={i.FfmpegVersion ? t('status.available') : t('status.missing')} /> <span className="mono muted break-all">{i.FfmpegVersion || t('server.ffmpegMissingHelp')}</span>
                </>,
                true
              )}
            </dl>
          ) : null}
        </section>
        <section className="panel">
          <h2 className="panel-title">{t('server.features')}</h2>
          {i ? (
            <dl className="kv-grid">
              {row(t('settings.groups.recording.title'), feature(i.RecordingEnabled))}
              {row(t('settings.groups.motion.title'), feature(i.MotionEnabled))}
              {row(t('settings.groups.analysis.title'), feature(i.AnalysisEnabled))}
              {row(t('settings.groups.discovery.title'), feature(i.DiscoveryEnabled))}
            </dl>
          ) : null}
          <h2 className="panel-title">{t('server.identity')}</h2>
          <dl className="kv-grid">
            {row(t('server.principal'), <span className="break-all">{principal && principal.PrincipalName}</span>)}
            {row(t('server.dashboardVersion'), <span className="mono">{APP_VERSION}</span>)}
            {row(
              t('server.repository'),
              <a href={REPOSITORY_URL} target="_blank" rel="noreferrer" className="mono break-all">
                {REPOSITORY_URL}
              </a>,
              true
            )}
            {row(
              t('topbar.discord'),
              <a href={DISCORD_URL} target="_blank" rel="noreferrer" className="mono break-all">
                {DISCORD_URL}
              </a>,
              true
            )}
          </dl>
        </section>
      </div>
      {i ? (
        <section className="panel">
          <h2 className="panel-title">{t('settings.groups.storage.title')}</h2>
          <dl className="kv-grid">
            {row(t('nav.footage'), formatSpan(i.RecordingRetentionHours, locale))}
            {row(t('nav.clips'), i.ClipRetentionDays ? formatSpan(i.ClipRetentionDays * 24, locale) : t('settings.forGood'))}
            {row(t('settings.fields.Media.StorageDirectory'), <span className="mono break-all">{i.StorageDirectory}</span>, true)}
            {row(t('settings.file'), <span className="mono break-all">{i.SettingsFile}</span>, true)}
          </dl>
        </section>
      ) : null}
      <section className="panel">
        <h2 className="panel-title">{t('server.urls.title')}</h2>
        <ul className="url-list">
          {urls.map(([k, url]) => (
            <li key={k}>
              <span className="url-label">{t(k)}</span>
              <code className="mono break-all">{url}</code>
              <CopyButton value={url} label={t('server.copyUrl', { name: t(k) })} />
            </li>
          ))}
        </ul>
      </section>
      <ExternalServicesCard serverUrl={serverUrl} />
    </div>
  );
}

export default ServerInfoView;
