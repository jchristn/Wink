import { useCallback, useEffect, useId, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { useLocale } from '../i18n';
import { formatRelativeTime } from '../i18n/formatters';
import PageHeader from '../components/PageHeader';
import ActionMenu from '../components/ActionMenu';
import DiscoveryPanel from '../components/DiscoveryPanel';
import ResourceView from '../components/ResourceView';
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

/** Cameras: the search, cards for the new ones it found, then a paged table of the others. */
function CamerasView() {
  const { t, locale } = useLocale();
  const navigate = useNavigate();
  const ids = useId();
  const [params, setParams] = useSearchParams();
  const { cameras, data, error, reload } = useCameras();
  const [version, setVersion] = useState(0);
  // Something changed the cameras: reload the cards and the table.
  const changed = useCallback(() => {
    reload();
    setVersion((v) => v + 1);
  }, [reload]);
  const discovery = useDiscovery(changed);
  const { dialogs, menu, setUp, move, add } = useCameraDialogs({ onChanged: changed });
  useInterval(reload, REFRESH_MS);

  useEffect(() => {
    if (params.get('add') !== '1') return;
    add();
    setParams(new URLSearchParams(), { replace: true });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [params]);

  const waiting = sortCameras(cameras.filter(isWaiting));
  const moved = sortCameras(cameras.filter((c) => !isWaiting(c) && c.DetectedHostname));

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

      {moved.map((c) => (
        <Notice
          key={c.Id}
          tone="warning"
          icon="wifi"
          title={c.Name + ': ' + t('cameras.moved', { address: c.DetectedHostname })}
          actions={
            <button type="button" className="button button-secondary button-sm" onClick={() => move(c)}>
              {t('cameras.useNewAddress')}
            </button>
          }
        />
      ))}

      {data && cameras.length ? (
        <ResourceView
          embedded
          collection="cameras"
          title={t('cameras.yours')}
          baseQuery={{ isNew: 'false' }}
          version={version}
          refreshMs={REFRESH_MS}
          operations={{ create: false, update: false, remove: false }}
          onOpen={(c) => navigate(cameraPath(c.Id))}
          extraActions={(c) => [
            { id: 'footage', label: t('nav.footage'), icon: 'history', onClick: () => navigate(footagePath(c.Id)) },
            ...menu(c).filter((item) => item.id !== 'json')
          ]}
          filters={[{ name: 'status', label: t('cameras.status'), options: STATUSES.map((s) => ({ value: s, label: t('enums.cameraStatus.' + s) })) }]}
          columns={[
            {
              key: 'Name',
              label: t('form.name'),
              pinned: true,
              render: (c) => (
                <Link to={cameraPath(c.Id)} className="camera-row-link">
                  <strong>{c.Name}</strong>
                </Link>
              )
            },
            {
              key: 'Status',
              label: t('cameras.status'),
              nowrap: true,
              render: (c) => (
                <span title={c.Status !== 'Online' && c.StatusMessage ? c.StatusMessage : undefined}>
                  <StatusBadge kind="camera" value={c.Status} />
                </span>
              )
            },
            { key: 'Location', label: t('cameras.location'), render: (c) => c.Location || '' },
            { key: 'RecordingMode', label: t('cameras.recording'), render: (c) => t('cameras.records.' + c.RecordingMode) },
            { key: 'Hostname', label: t('cameras.address'), render: (c) => (c.Hostname ? <bdi className="mono">{c.Hostname}</bdi> : t('common.unknown')) },
            { key: 'Model', label: t('cameras.model'), render: (c) => makeAndModel(c) || t('cameras.modelUnknown') },
            { key: 'FirmwareVersion', label: t('cameras.firmware'), defaultHidden: true, render: (c) => c.FirmwareVersion || t('common.unknown') },
            { key: 'LastSeenUtc', label: t('cameras.lastSeen'), nowrap: true, render: (c) => (c.LastSeenUtc ? formatRelativeTime(c.LastSeenUtc, locale) : '') }
          ]}
        />
      ) : null}
      {dialogs}
    </div>
  );
}

export default CamerasView;
