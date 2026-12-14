import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import PageHeader from '../components/PageHeader';
import StatusBadge from '../components/StatusBadge';
import Icon from '../components/Icon';
import { LivePlayer } from '../components/VideoPlayer';
import LiveWall from '../components/LiveWall';
import { EmptyState, ErrorBanner, LoadingState } from '../components/States';
import useCameras from '../hooks/useCameras';
import { useAutoRefreshTick } from '../context/AutoRefreshContext';
import usePersistedState from '../hooks/usePersistedState';
import { cameraPath, footagePath } from '../routes';
import { isWaiting } from '../utils/cameras';

const PER_PAGE = [1, 4, 9, 16];

/** Wall of live cameras. Each name opens the page of the camera. Full screen shows only the video, in rows and columns. */
function LiveView() {
  const { t } = useTranslation();
  const { cameras, loading, error, reload, data } = useCameras();
  const [perPage, setPerPage] = usePersistedState('wink.live.perPage', 4);
  const [page, setPage] = useState(0);
  const [wall, setWall] = useState(false);
  useAutoRefreshTick(reload);

  const active = cameras.filter((c) => c.Active && !isWaiting(c));
  const pages = Math.max(1, Math.ceil(active.length / perPage));
  const current = Math.min(page, pages - 1);
  const shown = active.slice(current * perPage, (current + 1) * perPage);

  return (
    <div className="view view-wide">
      <PageHeader
        title={t('nav.live')}
        summary={t('live.summary')}
        refresh={30}
        actions={
          <>
            <button type="button" className="button button-secondary" onClick={() => setWall(true)} disabled={!active.length}>
              <Icon name="expand" />
              {t('live.fullScreen')}
            </button>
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
                  <Icon name="chevronLeft" className="flip-rtl" />
                </button>
                {t('pagination.pageOf', { page: current + 1, pages })}
                <button type="button" className="icon-button" disabled={current >= pages - 1} onClick={() => setPage(current + 1)} aria-label={t('pagination.next')} title={t('pagination.next')}>
                  <Icon name="chevronRight" className="flip-rtl" />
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
          <Link to="/dashboard/cameras" className="button button-primary">
            {t('cameras.all')}
          </Link>
        </EmptyState>
      ) : null}
      {wall ? <LiveWall cameras={active} onExit={() => setWall(false)} /> : null}
      <div className={'live-grid live-grid-' + perPage}>
        {(wall ? [] : shown).map((c) => (
          <article key={c.Id} className="live-tile">
            {/* The picture opens the camera too; the name is the link for the keyboard and screen readers. */}
            <Link to={cameraPath(c.Id)} className="live-tile-media" tabIndex={-1} aria-hidden="true">
              {c.Status === 'Offline' ? (
                <div className="video-frame video-off">
                  <Icon name="alert" size={22} />
                  <span>{c.StatusMessage || t('enums.cameraStatus.Offline')}</span>
                </div>
              ) : (
                <LivePlayer cameraId={c.Id} quality={perPage === 1 ? 'high' : 'low'} label={t('live.videoOf', { name: c.Name })} />
              )}
            </Link>
            <div className="live-tile-bar">
              <Link to={cameraPath(c.Id)} className="live-tile-name truncate">
                {c.Name}
              </Link>
              <StatusBadge kind="camera" value={c.Status} />
              <Link to={footagePath(c.Id)} className="icon-button" aria-label={t('live.earlier', { name: c.Name })} title={t('live.earlier', { name: c.Name })}>
                <Icon name="history" />
              </Link>
            </div>
          </article>
        ))}
      </div>
    </div>
  );
}

export default LiveView;
