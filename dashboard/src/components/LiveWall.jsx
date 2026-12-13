import { useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { useLocale } from '../i18n';
import { formatSeconds } from '../i18n/formatters';
import Icon from './Icon';
import { LivePlayer } from './VideoPlayer';
import usePersistedState from '../hooks/usePersistedState';

const SIZES = [1, 2, 3, 4, 5, 6];
const ROTATE_SECONDS = [0, 5, 10, 15, 30, 60, 120, 180, 300];
const HIDE_MS = 3000;

/**
 * Full-screen wall of live cameras: only the video, in a grid of the chosen rows and columns. The controls show while the
 * mouse moves or a control has focus. With more cameras than fit, it can turn the pages by itself. Escape, or the exit
 * button, leaves it.
 */
function LiveWall({ cameras, onExit }) {
  const { t, locale } = useLocale();
  const wall = useRef(null);
  const [rows, setRows] = usePersistedState('wink.live.wallRows', 2);
  const [columns, setColumns] = usePersistedState('wink.live.wallColumns', 2);
  const [rotate, setRotate] = usePersistedState('wink.live.wallRotateSeconds', 0);
  const [page, setPage] = useState(0);
  const [controls, setControls] = useState(true);
  const [activity, setActivity] = useState(0);
  const lastActivity = useRef(0);
  const onExitRef = useRef(onExit);
  onExitRef.current = onExit;

  // Use the browser's own full screen when it has one. Leaving it, for example with Escape, also leaves the wall.
  useEffect(() => {
    const element = wall.current;
    let entered = false;
    const onChange = () => {
      if (document.fullscreenElement === element) entered = true;
      else if (entered) onExitRef.current();
    };
    const onKey = (e) => {
      if (e.key === 'Escape' && !document.fullscreenElement) onExitRef.current();
    };
    document.addEventListener('fullscreenchange', onChange);
    document.addEventListener('keydown', onKey);
    if (element.requestFullscreen) element.requestFullscreen().catch(() => {});
    const overflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    return () => {
      document.removeEventListener('fullscreenchange', onChange);
      document.removeEventListener('keydown', onKey);
      document.body.style.overflow = overflow;
      if (document.fullscreenElement === element && document.exitFullscreen) document.exitFullscreen().catch(() => {});
    };
  }, []);

  // Hide the controls when the mouse rests, unless one of them has focus.
  useEffect(() => {
    if (!controls) return undefined;
    const timer = setTimeout(() => {
      if (!wall.current || !wall.current.querySelector('.live-wall-bar')?.contains(document.activeElement)) setControls(false);
    }, HIDE_MS);
    return () => clearTimeout(timer);
  }, [controls, activity]);

  // Each movement keeps the controls up a little longer. At most twice a second, so that the grid is not drawn again on every movement.
  const wake = () => {
    const now = Date.now();
    if (controls && now - lastActivity.current < 500) return;
    lastActivity.current = now;
    setControls(true);
    setActivity((a) => a + 1);
  };

  const perPage = rows * columns;
  const pages = Math.max(1, Math.ceil(cameras.length / perPage));

  // Turn to the next page, and from the last back to the first, every few seconds.
  useEffect(() => {
    if (!rotate || pages < 2) return undefined;
    const timer = setInterval(() => setPage((p) => (Math.min(p, pages - 1) + 1) % pages), rotate * 1000);
    return () => clearInterval(timer);
  }, [rotate, pages]);

  const current = Math.min(page, pages - 1);
  const shown = cameras.slice(current * perPage, (current + 1) * perPage);
  const choose = (setter) => (e) => {
    setter(Number(e.target.value));
    setPage(0);
  };

  return createPortal(
    <div
      ref={wall}
      className={'live-wall' + (controls ? ' live-wall-controls' : '')}
      role="dialog"
      aria-modal="true"
      aria-label={t('live.fullScreen')}
      onMouseMove={wake}
      onFocus={wake}
    >
      <div className="live-wall-grid" style={{ gridTemplateColumns: 'repeat(' + columns + ', minmax(0, 1fr))', gridTemplateRows: 'repeat(' + rows + ', minmax(0, 1fr))' }}>
        {shown.map((c) => (
          <div key={c.Id} className="live-wall-tile">
            {c.Status === 'Offline' ? (
              <div className="video-frame video-off">
                <Icon name="alert" size={22} />
                <span>{c.StatusMessage || t('enums.cameraStatus.Offline')}</span>
              </div>
            ) : (
              <LivePlayer cameraId={c.Id} quality={perPage === 1 ? 'high' : 'low'} label={t('live.videoOf', { name: c.Name })} />
            )}
            <span className="live-wall-name truncate">{c.Name}</span>
          </div>
        ))}
      </div>
      <div className="live-wall-bar">
        <label className="live-wall-choice">
          {t('live.rows')}
          <select value={rows} onChange={choose(setRows)}>
            {SIZES.map((n) => (
              <option key={n} value={n}>
                {n}
              </option>
            ))}
          </select>
        </label>
        <label className="live-wall-choice">
          {t('live.columns')}
          <select value={columns} onChange={choose(setColumns)}>
            {SIZES.map((n) => (
              <option key={n} value={n}>
                {n}
              </option>
            ))}
          </select>
        </label>
        <label className="live-wall-choice">
          {t('live.rotate')}
          <select value={rotate} onChange={(e) => setRotate(Number(e.target.value))}>
            {ROTATE_SECONDS.map((n) => (
              <option key={n} value={n}>
                {n ? formatSeconds(n, locale) : t('live.rotateOff')}
              </option>
            ))}
          </select>
        </label>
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
        <button type="button" className="button button-secondary button-sm" onClick={onExit}>
          <Icon name="close" />
          {t('live.exitFullScreen')}
        </button>
      </div>
    </div>,
    document.body
  );
}

export default LiveWall;
