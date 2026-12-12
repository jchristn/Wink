import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import PageHeader from '../components/PageHeader';
import Modal from '../components/Modal';
import StatusBadge from '../components/StatusBadge';
import Icon from '../components/Icon';
import { LivePlayer } from '../components/VideoPlayer';
import { EmptyState, ErrorBanner, LoadingState } from '../components/States';
import useCameras from '../hooks/useCameras';
import useInterval from '../hooks/useInterval';
import usePersistedState from '../hooks/usePersistedState';

const PER_PAGE = [1, 4, 9, 16];

/** Wall of live cameras. Opening one shows the full-quality stream. */
function LiveView() {
  const { t } = useTranslation();
  const { canTenantWide } = useAuth();
  const { cameras, loading, error, reload, data } = useCameras();
  const [perPage, setPerPage] = usePersistedState('wink.live.perPage', 4);
  const [page, setPage] = useState(0);
  const [openId, setOpenId] = useState(null);
  useInterval(reload, 30000);

  const active = cameras.filter((c) => c.Active);
  const pages = Math.max(1, Math.ceil(active.length / perPage));
  const current = Math.min(page, pages - 1);
  const shown = active.slice(current * perPage, (current + 1) * perPage);
  const opened = active.find((c) => c.Id === openId) || null;

  return (
    <div className="view view-wide">
      <PageHeader
        title={t('nav.live')}
        summary={t('live.summary')}
        actions={
          <>
            <div className="segmented" role="group" aria-label={t('live.perPage')}>
              {PER_PAGE.map((n) => (
                <button
                  key={n}
                  type="button"
                  className={'segment' + (n === perPage ? ' active' : '')}
                  aria-pressed={n === perPage}
                  onClick={() => {
                    setPerPage(n);
                    setPage(0);
                  }}
                >
                  {n}
                </button>
              ))}
            </div>
            {pages > 1 ? (
              <span className="live-pager">
                <button type="button" className="icon-button" disabled={current === 0} onClick={() => setPage(current - 1)} aria-label={t('pagination.previous')} title={t('pagination.previous')}>
                  <Icon name="chevronLeft" />
                </button>
                {t('pagination.pageOf', { page: current + 1, pages })}
                <button type="button" className="icon-button" disabled={current >= pages - 1} onClick={() => setPage(current + 1)} aria-label={t('pagination.next')} title={t('pagination.next')}>
                  <Icon name="chevronRight" />
                </button>
              </span>
            ) : null}
          </>
        }
      />
      {error ? <ErrorBanner error={error} onRetry={reload} /> : null}
      {loading && !data ? <LoadingState /> : null}
      {data && !active.length ? (
        <EmptyState icon="video" title={t('live.none')} message={t('live.noneHelp')}>
          {canTenantWide('Camera', 'Create') ? (
            <Link to="/dashboard/cameras?add=1" className="button button-primary">
              {t('cameras.add')}
            </Link>
          ) : null}
        </EmptyState>
      ) : null}
      <div className={'live-grid live-grid-' + perPage}>
        {shown.map((c) => (
          <article key={c.Id} className="live-tile">
            {openId === c.Id ? <div className="video-frame" /> : <LivePlayer cameraId={c.Id} label={t('live.videoOf', { name: c.Name })} />}
            <div className="live-tile-bar">
              <strong className="truncate">{c.Name}</strong>
              <StatusBadge kind="camera" value={c.Status} />
              <button type="button" className="icon-button" onClick={() => setOpenId(c.Id)} aria-label={t('live.open', { name: c.Name })} title={t('live.open', { name: c.Name })}>
                <Icon name="external" />
              </button>
            </div>
          </article>
        ))}
      </div>
      <Modal open={!!opened} onClose={() => setOpenId(null)} title={opened ? opened.Name : ''} subtitle={opened && opened.Location} size="xl">
        {opened ? <LivePlayer cameraId={opened.Id} quality="high" controls label={t('live.videoOf', { name: opened.Name })} /> : null}
      </Modal>
    </div>
  );
}

export default LiveView;
