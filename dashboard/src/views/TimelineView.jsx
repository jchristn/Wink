import { useCallback, useId, useMemo, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatDate, formatDateTime, formatTime } from '../i18n/formatters';
import PageHeader from '../components/PageHeader';
import EventModal from '../components/EventModal';
import MotionHeatmap from '../components/MotionHeatmap';
import { EmptyState, ErrorBanner, LoadingState } from '../components/States';
import useCameras from '../hooks/useCameras';
import { useAutoRefreshTick } from '../context/AutoRefreshContext';
import useRemote from '../hooks/useRemote';
import { TIMELINE_RANGES, eventSpan, rowsByCamera, timelineRange, timelineTicks, timelineWindow } from '../shared/eventTimeline';

const PAGE = 1000;
const MAX_PAGES = 5;

/** Fetch the events of a window, page by page, up to a limit. */
async function loadEvents(apiClient, from, to) {
  const events = [];
  let token = null;
  for (let page = 0; page < MAX_PAGES; page += 1) {
    const result = await apiClient.list('events', { fromUtc: new Date(from), toUtc: new Date(to), maxResults: PAGE, continuationToken: token });
    events.push(...result.items);
    if (result.endOfResults || !result.continuationToken) break;
    token = result.continuationToken;
  }
  return events.filter((e) => e.EventType !== 'CameraDiscovered');
}

/**
 * Events of every camera over the last hour, day, or week: a row per camera, time across, and a mark for each event in
 * one colour when it needs review and another when it was reviewed. A mark opens the event, with its video.
 */
function TimelineView() {
  const { t, locale } = useLocale();
  const ids = useId();
  const { apiClient } = useAuth();
  const { cameras, nameOf } = useCameras();
  const [search, setSearch] = useSearchParams();
  const navigate = useNavigate();
  const rangeId = timelineRange(search.get('range')).id;
  const heatmap = search.get('view') === 'heatmap';
  const set = (changes) =>
    setSearch(
      (prev) => {
        const next = new URLSearchParams(prev);
        for (const [key, value] of Object.entries(changes)) {
          if (value) next.set(key, value);
          else next.delete(key);
        }
        return next;
      },
      { replace: true }
    );
  const range = timelineRange(rangeId);
  const [open, setOpen] = useState(null);

  const remote = useRemote(
    async () => {
      const window = timelineWindow(rangeId);
      return { ...window, events: await loadEvents(apiClient, window.from, window.to) };
    },
    [apiClient, rangeId],
    { enabled: !heatmap }
  );
  const { data, error, reload, setData } = remote;
  useAutoRefreshTick(useCallback(() => {
    if (!heatmap) reload();
  }, [heatmap, reload]));

  const rows = useMemo(() => (data ? rowsByCamera(cameras, data.events) : []), [cameras, data]);
  const ticks = useMemo(() => (data ? timelineTicks(data.from, data.to, range.tickMs) : []), [data, range.tickMs]);
  const toReview = data ? data.events.filter((e) => !e.Acknowledged).length : 0;

  const review = useCallback(
    async (event) => {
      const next = await apiClient.acknowledgeEvent(event.Id, !event.Acknowledged);
      setData((d) => (d ? { ...d, events: d.events.map((e) => (e.Id === next.Id ? { ...e, ...next } : e)) } : d));
      setOpen((o) => (o && o.Id === next.Id ? { ...o, ...next } : o));
    },
    [apiClient, setData]
  );

  const tickLabel = (at) => (range.id === 'week' ? formatDate(at, locale, { weekday: 'short', day: 'numeric' }) : formatTime(at, locale, { timeStyle: 'short' }));
  const markLabel = (e, name) =>
    t('timeline.mark', {
      type: t('enums.eventType.' + e.EventType),
      camera: name,
      time: formatDateTime(e.StartUtc, locale, { dateStyle: 'medium', timeStyle: 'short' }),
      status: e.Acknowledged ? t('events.reviewed') : t('timeline.notReviewed')
    });

  return (
    <div className="view view-wide">
      <PageHeader title={t('nav.timeline')} summary={t('timeline.summary')} refresh={30} />
      <div className="timeline-controls">
        <span className="field-label" id={ids + 'range'}>
          {t('chart.range')}
        </span>
        <div className="segmented" role="group" aria-labelledby={ids + 'range'}>
          {TIMELINE_RANGES.map((r) => (
            <button key={r.id} type="button" className={'segment' + (r.id === rangeId ? ' active' : '')} aria-pressed={r.id === rangeId} onClick={() => set({ range: r.id === 'day' ? null : r.id })}>
              {t('chart.ranges.' + r.id)}
            </button>
          ))}
        </div>
        <span className="field-label" id={ids + 'view'}>
          {t('timeline.show')}
        </span>
        <div className="segmented" role="group" aria-labelledby={ids + 'view'}>
          {['events', 'heatmap'].map((id) => (
            <button key={id} type="button" className={'segment' + ((id === 'heatmap') === heatmap ? ' active' : '')} aria-pressed={(id === 'heatmap') === heatmap} onClick={() => set({ view: id === 'heatmap' ? 'heatmap' : null })}>
              {t('timeline.views.' + id)}
            </button>
          ))}
        </div>
        {heatmap ? null : (
        <ul className="timeline-legend" aria-label={t('timeline.legend')}>
          <li>
            <span className="timeline-swatch is-new" />
            {t('timeline.notReviewed')}
          </li>
          <li>
            <span className="timeline-swatch is-reviewed" />
            {t('events.reviewed')}
          </li>
        </ul>
        )}
        {data && !heatmap ? <span className="muted timeline-count">{t('timeline.toReview', { count: toReview })}</span> : null}
      </div>

      {heatmap ? (
        <MotionHeatmap
          rangeId={rangeId}
          cameraId=""
          onSelect={(cameraId, window) => window && navigate('/dashboard/events?' + new URLSearchParams({ layout: 'pictures', camera: cameraId, fromUtc: window.fromUtc, toUtc: window.toUtc }))}
        />
      ) : null}
      {!heatmap && error ? <ErrorBanner error={error} onRetry={reload} /> : null}
      {!heatmap && !data && !error ? <LoadingState /> : null}
      {!heatmap && data && !rows.length ? <EmptyState icon="activity" title={t('timeline.empty')} /> : null}
      {!heatmap && data && rows.length ? (
        <div className="event-timeline" role="group" aria-label={t('timeline.label')}>
          {rows.map((row) => (
            <div className="event-timeline-row" key={row.id}>
              <div className="event-timeline-name truncate" title={row.name}>
                {row.name}
              </div>
              <div className="event-timeline-track">
                {ticks.map((tick) => (
                  <span key={tick.time} className="event-timeline-grid" style={{ insetInlineStart: tick.percent + '%' }} aria-hidden="true" />
                ))}
                {row.events.map((e) => {
                  const span = eventSpan(e, data.from, data.to);
                  const label = markLabel(e, row.name);
                  return (
                    <button
                      key={e.Id}
                      type="button"
                      className={'event-timeline-mark' + (e.Acknowledged ? ' is-reviewed' : ' is-new')}
                      style={{ insetInlineStart: span.left + '%', width: span.width + '%' }}
                      aria-label={label}
                      title={label}
                      onClick={() => setOpen(e)}
                    />
                  );
                })}
              </div>
            </div>
          ))}
          <div className="event-timeline-row event-timeline-axis" aria-hidden="true">
            <div className="event-timeline-name" />
            <div className="event-timeline-track">
              {ticks.map((tick) => (
                <span key={tick.time} className="event-timeline-tick" style={{ insetInlineStart: tick.percent + '%' }}>
                  {tickLabel(tick.time)}
                </span>
              ))}
            </div>
          </div>
        </div>
      ) : null}

      <EventModal
        event={open}
        cameraName={open ? nameOf(open.CameraId) : ''}
        onClose={() => setOpen(null)}
        onReview={review}
      />
    </div>
  );
}

export default TimelineView;
