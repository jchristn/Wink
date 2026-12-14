import { useCallback, useEffect, useRef, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatDuration, formatPercent, formatRelativeTime } from '../i18n/formatters';
import useInterval from '../hooks/useInterval';
import { recentStart } from '../shared/motion';
import { describeError } from '../utils/errors';
import EventModal from './EventModal';
import Icon from './Icon';
import { EmptyState, ErrorBanner, LoadingState } from './States';

export const RECENT_REFRESH_MS = 15000;

/** Keep the newest page, and the older pages already loaded below it, without repeats. */
function mergePages(first, older) {
  const seen = new Set(first.map((e) => e.Id));
  const oldest = first.length ? new Date(first[first.length - 1].StartUtc).getTime() : Infinity;
  return [...first, ...older.filter((e) => !seen.has(e.Id) && new Date(e.StartUtc).getTime() <= oldest)];
}

/** One motion event as a card: the picture, the camera, when, how long, and how much of the picture moved. */
function MotionCard({ event, cameraName, now, onOpen }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const exact = formatDateTime(event.StartUtc, locale, { dateStyle: 'medium', timeStyle: 'medium' });
  const length = event.EndUtc ? formatDuration(new Date(event.EndUtc) - new Date(event.StartUtc), locale) : t('events.ongoing');
  return (
    <li>
      <button type="button" className="motion-card" onClick={() => onOpen(event)}>
        {event.SnapshotUrl ? (
          <img className="motion-card-picture" src={apiClient.mediaUrl(event.SnapshotUrl)} alt={t('events.snapshotOf', { name: cameraName })} loading="lazy" />
        ) : (
          <span className="motion-card-picture motion-card-empty">
            <Icon name="image" size={22} />
            <span>{t('motion.noPicture')}</span>
          </span>
        )}
        <span className="motion-card-body">
          <span className="motion-card-camera">{cameraName}</span>
          <time className="motion-card-time" dateTime={event.StartUtc} title={exact}>
            {formatRelativeTime(event.StartUtc, locale, now)}
          </time>
          <span className="motion-card-meta">
            <span>{length}</span>
            <span>{t('motion.score', { value: formatPercent(event.Score, locale, 0) })}</span>
          </span>
        </span>
      </button>
    </li>
  );
}

/**
 * Motion events, newest first, as a grid of pictures. Reloads every 15 seconds while the page is visible, keeping the older
 * pages that were loaded with Load more. `fromUtc` and `toUtc` replace the range when given.
 */
function RecentMotion({ rangeId, cameraId, fromUtc = null, toUtc = null, nameOf }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const [items, setItems] = useState(null);
  const [token, setToken] = useState(null);
  const [error, setError] = useState(null);
  const [loadingMore, setLoadingMore] = useState(false);
  const [now, setNow] = useState(() => Date.now());
  const [open, setOpen] = useState(null);
  const seq = useRef(0);
  const filterKey = [rangeId, cameraId, fromUtc, toUtc].join('|');
  const lastKey = useRef(filterKey);

  const query = useCallback(
    () => ({ cameraId: cameraId || null, fromUtc: fromUtc || recentStart(rangeId), toUtc: toUtc || null }),
    [rangeId, cameraId, fromUtc, toUtc]
  );

  const loadFirst = useCallback(async () => {
    seq.current += 1;
    const mine = seq.current;
    const fresh = lastKey.current !== filterKey;
    lastKey.current = filterKey;
    try {
      const page = await apiClient.listMotion(query());
      if (mine !== seq.current) return;
      setItems((old) => (old && !fresh ? mergePages(page.items, old) : page.items));
      setToken((old) => (old && !fresh ? old : page.endOfResults ? null : page.continuationToken));
      setError(null);
      setNow(Date.now());
    } catch (err) {
      if (mine === seq.current) setError(err);
    }
  }, [apiClient, query, filterKey]);

  useEffect(() => {
    setItems(null);
    setToken(null);
    loadFirst();
  }, [loadFirst]);

  useInterval(() => {
    if (typeof document === 'undefined' || !document.hidden) loadFirst();
  }, RECENT_REFRESH_MS);

  useEffect(() => {
    const onVisible = () => {
      if (!document.hidden) loadFirst();
    };
    document.addEventListener('visibilitychange', onVisible);
    return () => document.removeEventListener('visibilitychange', onVisible);
  }, [loadFirst]);

  const loadMore = async () => {
    if (!token) return;
    setLoadingMore(true);
    try {
      const page = await apiClient.listMotion({ ...query(), continuationToken: token });
      setItems((old) => {
        const seen = new Set((old || []).map((e) => e.Id));
        return [...(old || []), ...page.items.filter((e) => !seen.has(e.Id))];
      });
      setToken(page.endOfResults ? null : page.continuationToken);
    } catch (err) {
      notify('error', 'form.failed', {}, describeError(t, err));
    } finally {
      setLoadingMore(false);
    }
  };

  const review = async (event) => {
    const next = await apiClient.acknowledgeEvent(event.Id, !event.Acknowledged);
    setOpen((o) => (o ? next : null));
    setItems((old) => (old || []).map((e) => (e.Id === next.Id ? next : e)));
  };

  return (
    <div className="motion-recent">
      {error ? <ErrorBanner error={error} onRetry={loadFirst} /> : null}
      {items === null && !error ? <LoadingState /> : null}
      {items && !items.length ? <EmptyState icon="video" title={t('motion.none')} message={t('motion.noneHelp')} /> : null}
      {items && items.length ? (
        <ul className="recent-motion-grid" aria-label={t('events.layouts.pictures')}>
          {items.map((e) => (
            <MotionCard key={e.Id} event={e} cameraName={nameOf(e.CameraId)} now={now} onOpen={setOpen} />
          ))}
        </ul>
      ) : null}
      {items && items.length && token ? (
        <div className="motion-more">
          <button type="button" className="button button-secondary" onClick={loadMore} disabled={loadingMore}>
            {loadingMore ? t('common.loading') : t('motion.loadMore')}
          </button>
        </div>
      ) : null}
      {items && items.length ? (
        <p className="motion-updated">{t('common.updatedAt', { time: formatDateTime(now, locale, { timeStyle: 'medium' }) })}</p>
      ) : null}
      <EventModal event={open} cameraName={open ? nameOf(open.CameraId) : ''} onClose={() => setOpen(null)} onReview={review} />
    </div>
  );
}

export default RecentMotion;
