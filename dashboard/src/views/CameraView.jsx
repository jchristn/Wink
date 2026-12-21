import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatRelativeTime } from '../i18n/formatters';
import PageHeader from '../components/PageHeader';
import ActionMenu from '../components/ActionMenu';
import CameraDevicePanel from '../components/CameraDevicePanel';
import CopyableId from '../components/CopyableId';
import EventStrip from '../components/EventStrip';
import Icon from '../components/Icon';
import StatusBadge from '../components/StatusBadge';
import { LivePlayer } from '../components/VideoPlayer';
import { EmptyState, ErrorBanner, LoadingState, Notice } from '../components/States';
import useCameraDialogs from '../hooks/useCameraDialogs';
import { useAutoRefreshTick } from '../context/AutoRefreshContext';
import useRemote from '../hooks/useRemote';
import { footagePath } from '../routes';
import { makeAndModel } from '../utils/cameras';
import { useConnectionHint, useVideoQuality } from '../components/QualityPicker';
import { VIDEO_QUALITIES } from '../shared/quality';


/** One camera: live video, what it is, what it recorded, and its settings. */
function CameraView() {
  const { t, locale } = useLocale();
  const { id } = useParams();
  const navigate = useNavigate();
  const { apiClient } = useAuth();
  const [quality, setQuality] = useVideoQuality('wink.camera.quality');
  const [liveQuality, setLiveQuality] = useState(null);
  useConnectionHint();
  const [version, setVersion] = useState(0);
  const { data: camera, error, reload } = useRemote(() => apiClient.get('cameras', id), [apiClient, id, version]);
  const { dialogs, menu, setUp, move, edit } = useCameraDialogs({ onChanged: () => setVersion((v) => v + 1), onDeleted: () => navigate('/dashboard/cameras') });
  useAutoRefreshTick(reload);

  if (!camera) {
    return (
      <div className="view">
        <PageHeader title={t('cameras.camera')} refresh={15} />
        {error && error.status === 404 ? (
          <EmptyState icon="video" title={t('cameras.gone')}>
            <Link to="/dashboard/cameras" className="button button-primary">
              {t('cameras.all')}
            </Link>
          </EmptyState>
        ) : error ? (
          <ErrorBanner error={error} onRetry={reload} />
        ) : (
          <LoadingState />
        )}
      </div>
    );
  }

  const signIn = camera.IsNew || camera.Status === 'NeedsSignIn';
  const watchable = camera.Active && !signIn && !!camera.MainStreamUrl;
  const unknown = <span className="muted">{t('common.unknown')}</span>;
  const facts = [
    [t('cameras.model'), makeAndModel(camera) || unknown],
    [t('cameras.address'), camera.Hostname ? <bdi className="mono">{camera.Hostname}</bdi> : unknown],
    [
      t('cameras.device.webPage'),
      camera.WebUrl ? (
        <a href={camera.WebUrl} target="_blank" rel="noopener noreferrer" className="mono">
          {camera.WebUrl}
        </a>
      ) : (
        unknown
      )
    ],
    [t('cameras.firmware'), camera.FirmwareVersion || unknown],
    [t('cameras.serial'), camera.SerialNumber ? <CopyableId value={camera.SerialNumber} label={t('common.copy')} /> : unknown],
    [t('cameras.recordingMode'), t('enums.recordingMode.' + camera.RecordingMode)],
    [t('cameras.motion'), camera.MotionEnabled ? t('common.enabled') : t('common.disabled')],
    [t('cameras.audio'), camera.AudioEnabled ? t('common.enabled') : t('common.disabled')],
    [t('cameras.lastSeen'), camera.LastSeenUtc ? <span title={formatDateTime(camera.LastSeenUtc, locale)}>{formatRelativeTime(camera.LastSeenUtc, locale)}</span> : t('common.never')]
  ];

  return (
    <div className="view">
      <PageHeader
        title={camera.Name}
        refresh={15}
        summary={camera.Location}
        back={{ to: '/dashboard/cameras', label: t('cameras.all') }}
        actions={
          <>
            <StatusBadge kind="camera" value={camera.Status} />
            <Link to={footagePath(camera.Id)} className="button button-primary">
              <Icon name="history" />
              {t('cameras.watchEarlier')}
            </Link>
            <ActionMenu items={menu(camera)} label={t('cameras.menuOf', { name: camera.Name })} />
          </>
        }
      />
      {camera.DetectedHostname ? (
        <Notice
          tone="warning"
          icon="wifi"
          title={t('cameras.moved', { address: camera.DetectedHostname })}
          actions={
            <button type="button" className="button button-secondary button-sm" onClick={() => move(camera)}>
              {t('cameras.useNewAddress')}
            </button>
          }
        >
          {t('cameras.movedHelp')}
        </Notice>
      ) : null}
      {camera.Status === 'Offline' && camera.StatusMessage ? <Notice tone="danger" icon="alert" title={t('cameras.offlineTitle')}>{camera.StatusMessage}</Notice> : null}

      <div className="camera-layout">
        <section className="live-stage" aria-label={t('live.videoOf', { name: camera.Name })}>
          {watchable ? (
            <>
              <LivePlayer key={version + quality} cameraId={camera.Id} quality={quality} onQuality={setLiveQuality} controls label={t('live.videoOf', { name: camera.Name })} />
              <div className="live-stage-bar">
                <span className="live-mark">{t('live.live')}</span>
                <div className="segmented" role="group" aria-label={t('live.quality')}>
                  {VIDEO_QUALITIES.map((q) => (
                    <button
                      key={q}
                      type="button"
                      className={'segment' + (q === quality ? ' active' : '')}
                      aria-pressed={q === quality}
                      title={q === 'auto' ? t('live.autoHelp') : undefined}
                      onClick={() => setQuality(q)}
                    >
                      {q === 'auto' && quality === 'auto' && liveQuality ? t('live.auto') + ' (' + t('live.' + liveQuality) + ')' : t('live.' + q)}
                    </button>
                  ))}
                </div>
              </div>
            </>
          ) : (
            <div className="panel live-stage-empty">
              {signIn ? (
                <EmptyState icon="lock" title={camera.IsNew ? t('cameras.setUpTitle') : t('enums.cameraStatus.NeedsSignIn')} message={t('cameras.signInHelp')}>
                  <button type="button" className="button button-primary" onClick={() => setUp(camera)}>
                    {camera.IsNew ? t('cameras.setUp') : t('cameras.signIn')}
                  </button>
                </EmptyState>
              ) : !camera.Active ? (
                <EmptyState icon="power" title={t('cameras.isOff')} message={t('cameras.isOffHelp')} />
              ) : (
                <EmptyState icon="video" title={t('cameras.noStream')} message={t('cameras.noStreamHelp')}>
                  <button type="button" className="button button-primary" onClick={() => edit(camera)}>
                    {t('cameras.settings')}
                  </button>
                </EmptyState>
              )}
            </div>
          )}
        </section>
        <section className="panel" aria-labelledby="camera-about">
          <div className="panel-header">
            <h2 id="camera-about" className="panel-title">
              {t('cameras.about')}
            </h2>
            <button type="button" className="button button-link button-sm" onClick={() => edit(camera)}>
              {t('cameras.settings')}
            </button>
          </div>
          <dl className="fact-list">
            {facts.map(([label, value]) => (
              <div key={label}>
                <dt>{label}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
        </section>
      </div>
      {signIn ? null : <CameraDevicePanel camera={camera} onSignIn={() => setUp(camera)} />}
      <EventStrip cameraId={camera.Id} nameOf={() => camera.Name} />
      {dialogs}
    </div>
  );
}

export default CameraView;
