import { useEffect, useId, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { useLocale } from '../i18n';
import { formatRelativeTime } from '../i18n/formatters';
import PageHeader from '../components/PageHeader';
import ActionMenu from '../components/ActionMenu';
import CameraPicture from '../components/CameraPicture';
import DiscoveryPanel from '../components/DiscoveryPanel';
import Icon from '../components/Icon';
import StatusBadge from '../components/StatusBadge';
import { EmptyState, ErrorBanner, LoadingState, Notice } from '../components/States';
import useCameraDialogs from '../hooks/useCameraDialogs';
import useCameras from '../hooks/useCameras';
import useDiscovery from '../hooks/useDiscovery';
import useInterval from '../hooks/useInterval';
import { cameraPath, footagePath } from '../routes';
import { isWaiting, makeAndModel, sortCameras } from '../utils/cameras';

const REFRESH_MS = 10000;
const STATUSES = ['Online', 'Offline', 'NeedsSignIn', 'Unknown', 'Disabled'];
const SEARCH_FROM = 9;

function Facts({ camera }) {
  const { t } = useLocale();
  const facts = [
    ['cameras.model', makeAndModel(camera) || t('cameras.modelUnknown')],
    ['cameras.address', camera.Hostname ? <bdi className="mono">{camera.Hostname}</bdi> : t('common.unknown')],
    ['cameras.firmware', camera.FirmwareVersion || t('common.unknown')]
  ];
  return (
    <dl className="camera-facts">
      {facts.map(([key, value]) => (
        <div key={key}>
          <dt>{t(key)}</dt>
          <dd>{value}</dd>
        </div>
      ))}
    </dl>
  );
}

/** Cameras, the new ones that the search found first, with the search itself above them. */
function CamerasView() {
  const { t, locale } = useLocale();
  const navigate = useNavigate();
  const ids = useId();
  const [params, setParams] = useSearchParams();
  const { cameras, data, error, reload } = useCameras();
  const discovery = useDiscovery(reload);
  const { dialogs, menu, setUp, move, add } = useCameraDialogs({ onChanged: reload });
  const [search, setSearch] = useState('');
  useInterval(reload, REFRESH_MS);

  useEffect(() => {
    if (params.get('add') !== '1') return;
    add();
    setParams(new URLSearchParams(), { replace: true });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [params]);

  const status = STATUSES.includes(params.get('status')) ? params.get('status') : '';
  const waiting = sortCameras(cameras.filter(isWaiting));
  const known = sortCameras(cameras.filter((c) => !isWaiting(c)));
  const words = search.trim().toLowerCase();
  const shown = known.filter((c) => (!status || c.Status === status) && (!words || [c.Name, c.Location, c.Hostname, c.Manufacturer, c.Model].join(' ').toLowerCase().includes(words)));

  return (
    <div className="view">
      <PageHeader
        title={t('nav.cameras')}
        summary={t('cameras.summary')}
        actions={
          <button type="button" className="button button-secondary" onClick={add}>
            <Icon name="plus" />
            {t('cameras.addByHand')}
          </button>
        }
      />
      <DiscoveryPanel discovery={discovery} />
      {error ? <ErrorBanner error={error} onRetry={reload} /> : null}
      {!data && !error ? <LoadingState /> : null}

      {waiting.length ? (
        <section aria-labelledby={ids + 'new'} className="stack">
          <h2 id={ids + 'new'} className="section-title">
            {t('cameras.waiting')}
          </h2>
          <ul className="new-cameras">
            {waiting.map((c) => (
              <li key={c.Id} className="panel new-camera">
                <div className="new-camera-head">
                  <span className="new-camera-icon">
                    <Icon name={c.IsNew ? 'video' : 'lock'} size={20} />
                  </span>
                  <div>
                    <h3>{c.IsNew ? makeAndModel(c) || t('enums.eventType.CameraDiscovered') : c.Name}</h3>
                    <p className="muted">{c.IsNew ? t('cameras.foundAgo', { time: formatRelativeTime(c.DiscoveredUtc || c.CreatedUtc, locale) }) : c.StatusMessage || t('enums.cameraStatus.NeedsSignIn')}</p>
                  </div>
                  <ActionMenu items={menu(c)} label={t('cameras.menuOf', { name: c.Name })} />
                </div>
                <Facts camera={c} />
                <button type="button" className="button button-primary" onClick={() => setUp(c)}>
                  {c.IsNew ? t('cameras.setUp') : t('cameras.signIn')}
                </button>
              </li>
            ))}
          </ul>
        </section>
      ) : null}

      {data && !cameras.length ? (
        <section className="panel">
          <EmptyState icon="video" title={t('cameras.none')} message={discovery.searching ? t('cameras.noneSearching') : t('cameras.noneHelp')}>
            <button type="button" className="button button-secondary" onClick={add}>
              {t('cameras.addByHand')}
            </button>
          </EmptyState>
        </section>
      ) : null}

      {known.length ? (
        <section aria-labelledby={ids + 'known'} className="stack">
          <div className="section-head">
            <h2 id={ids + 'known'} className="section-title">
              {t('cameras.yours')}
            </h2>
            {known.length >= SEARCH_FROM || status ? (
              <div className="section-filters">
                <input type="search" className="input-sm" value={search} onChange={(e) => setSearch(e.target.value)} placeholder={t('form.search')} aria-label={t('form.search')} />
                <select className="select-compact" value={status} aria-label={t('cameras.status')} onChange={(e) => setParams(e.target.value ? { status: e.target.value } : {}, { replace: true })}>
                  <option value="">{t('cameras.anyStatus')}</option>
                  {STATUSES.map((s) => (
                    <option key={s} value={s}>
                      {t('enums.cameraStatus.' + s)}
                    </option>
                  ))}
                </select>
              </div>
            ) : null}
          </div>
          {!shown.length ? <EmptyState compact title={t('form.noMatches')} message={t('form.noMatchesHelp')} /> : null}
          <ul className="camera-list">
            {shown.map((c) => (
              <li key={c.Id} className="camera-row">
                <CameraPicture camera={c} refreshMs={120000} />
                <div className="camera-row-main">
                  <div className="camera-row-title">
                    <h3>
                      <Link to={cameraPath(c.Id)} className="camera-row-link">
                        {c.Name}
                      </Link>
                    </h3>
                    <StatusBadge kind="camera" value={c.Status} />
                  </div>
                  <p className="muted">
                    {[c.Location, t('cameras.records.' + c.RecordingMode), c.Status !== 'Online' && c.LastSeenUtc ? t('cameras.seen', { time: formatRelativeTime(c.LastSeenUtc, locale) }) : null].filter(Boolean).join(' · ')}
                  </p>
                  {c.Status !== 'Online' && c.StatusMessage ? <p className="text-danger" dir="auto">{c.StatusMessage}</p> : null}
                  <Facts camera={c} />
                  {c.DetectedHostname ? (
                    <Notice
                      tone="warning"
                      icon="wifi"
                      title={t('cameras.moved', { address: c.DetectedHostname })}
                      actions={
                        <button type="button" className="button button-secondary button-sm" onClick={() => move(c)}>
                          {t('cameras.useNewAddress')}
                        </button>
                      }
                    />
                  ) : null}
                </div>
                <div className="camera-row-actions">
                  <button type="button" className="button button-secondary button-sm" onClick={() => navigate(footagePath(c.Id))}>
                    <Icon name="history" />
                    {t('nav.footage')}
                  </button>
                  <ActionMenu items={menu(c)} label={t('cameras.menuOf', { name: c.Name })} />
                </div>
              </li>
            ))}
          </ul>
        </section>
      ) : null}
      {dialogs}
    </div>
  );
}

export default CamerasView;
