import { useCallback, useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatMotionLength, formatNumber, formatTime } from '../i18n/formatters';
import useElementWidth from '../hooks/useElementWidth';
import useInterval from '../hooks/useInterval';
import useRemote from '../hooks/useRemote';
import { HEAT_LEVELS, bucketWindow, heatLevel, heatmapWindow, isLabelled, labelStep, motionRange, roundSeconds } from '../shared/motion';
import { EmptyState, ErrorBanner, LoadingState } from './States';

export const HEATMAP_REFRESH_MS = 60000;
const NAME_WIDTH = 132;
const NAME_WIDTH_NARROW = 92;
const TOTAL_WIDTH = 88;
const MIN_CELL = 20;
const MAX_CELL = 64;
// Room for one time label, such as "12:00 PM" or "Sun 14".
const LABEL_WIDTH = 64;

/** Short label under a column: a time, and the weekday at midnight in a week. */
function columnLabel(start, rangeId, locale) {
  const d = new Date(start);
  if (rangeId === 'week' && d.getHours() === 0) return formatDateTime(d, locale, { weekday: 'short' });
  return formatTime(d, locale, { hour: 'numeric', minute: '2-digit' });
}

/** Start and end of a column in words, with the weekday for a week. */
function spanText(bucket, rangeId, locale) {
  const options = rangeId === 'week' ? { weekday: 'short', hour: 'numeric', minute: '2-digit' } : { hour: 'numeric', minute: '2-digit' };
  return { from: formatDateTime(bucket.BucketStartUtc, locale, options), to: formatDateTime(bucket.BucketEndUtc, locale, options) };
}

/** Swatches from none to the most motion. */
function Legend() {
  const { t } = useLocale();
  return (
    <div className="heatmap-legend">
      <span className="heatmap-legend-title">{t('motion.legend')}</span>
      <span className="heatmap-legend-item">
        <span className="heat-swatch heat-0" aria-hidden="true" />
        {t('motion.legendNone')}
      </span>
      <span className="heatmap-legend-item">
        {t('motion.legendLess')}
        {Array.from({ length: HEAT_LEVELS }, (_, i) => (
          <span key={i} className={'heat-swatch heat-' + (i + 1)} aria-hidden="true" />
        ))}
        {t('motion.legendMore')}
      </span>
    </div>
  );
}

/**
 * Motion per camera and time: one row per camera and one column per bucket, darker for more seconds of motion. A cell
 * with motion is a button that calls onSelect(cameraId, { fromUtc, toUtc }).
 */
function MotionHeatmap({ rangeId, cameraId, onSelect }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const [ref, width] = useElementWidth(960);
  const [tick, setTick] = useState(0);
  const range = motionRange(rangeId);
  const heatmap = useRemote(
    // tick asks again with a window that has moved on.
    () => apiClient.getEventHeatmap({ ...heatmapWindow(rangeId), cameraId: cameraId || null }),
    [apiClient, rangeId, cameraId, tick]
  );
  const refresh = useCallback(() => {
    if (typeof document === 'undefined' || !document.hidden) setTick((n) => n + 1);
  }, []);
  useInterval(refresh, HEATMAP_REFRESH_MS);
  useEffect(() => {
    document.addEventListener('visibilitychange', refresh);
    return () => document.removeEventListener('visibilitychange', refresh);
  }, [refresh]);

  const data = heatmap.data;
  const buckets = (data && data.Buckets) || [];
  const count = buckets.length || range.bucketCount;
  const nameWidth = width < 560 ? NAME_WIDTH_NARROW : NAME_WIDTH;
  const cell = Math.min(MAX_CELL, Math.max(MIN_CELL, Math.floor((width - nameWidth - TOTAL_WIDTH) / count)));
  const step = labelStep(count, cell, LABEL_WIDTH, range.labelSteps);
  const max = data ? data.MaxMotionSeconds : 0;
  const motionText = (seconds) => formatMotionLength(roundSeconds(seconds), locale);
  const eventsText = (n) => t('motion.events', { count: n, formattedCount: formatNumber(n, locale) });

  return (
    <section className="heatmap-panel" aria-label={t('motion.heatmapLabel')}>
      <p className="heatmap-help">{t('motion.heatmapHelp')}</p>
      {heatmap.error ? <ErrorBanner error={heatmap.error} onRetry={heatmap.reload} /> : null}
      <div ref={ref} className="heatmap-measure">
        {!data && !heatmap.error ? <LoadingState /> : null}
        {data && !data.Cameras.length ? <EmptyState icon="video" title={t('cameras.none')} /> : null}
        {data && data.Cameras.length ? (
          <div className="heatmap-scroll">
            <table className="heatmap" style={{ width: nameWidth + TOTAL_WIDTH + cell * count }}>
              <caption className="sr-only">{t('motion.heatmapLabel')}</caption>
              <colgroup>
                <col style={{ width: nameWidth }} />
                {buckets.map((b) => (
                  <col key={b.BucketStartUtc} style={{ width: cell }} />
                ))}
                <col style={{ width: TOTAL_WIDTH }} />
              </colgroup>
              <tbody>
                {data.Cameras.map((row) => (
                  <tr key={row.CameraId}>
                    <th scope="row" className="heatmap-name" title={row.CameraName}>
                      {row.CameraName}
                    </th>
                    {row.Cells.map((c, i) => {
                      const bucket = buckets[i];
                      if (!bucket) return null;
                      const span = spanText(bucket, rangeId, locale);
                      const level = heatLevel(c, max);
                      const label = level
                        ? t('motion.cell', { camera: row.CameraName, ...span, events: eventsText(c.Count), seconds: motionText(c.MotionSeconds) })
                        : t('motion.cellNone', { camera: row.CameraName, ...span });
                      return (
                        <td key={bucket.BucketStartUtc} className="heatmap-cell">
                          {level ? (
                            <button
                              type="button"
                              className={'heat heat-' + level}
                              title={label}
                              aria-label={label}
                              onClick={() => onSelect(row.CameraId, bucketWindow(data, i))}
                            />
                          ) : (
                            <span className="heat heat-0" title={label}>
                              <span className="sr-only">{label}</span>
                            </span>
                          )}
                        </td>
                      );
                    })}
                    <td className="heatmap-total" title={t('motion.rowTotal', { events: eventsText(row.TotalCount), seconds: motionText(row.TotalMotionSeconds) })}>
                      <span className="heatmap-total-count">{formatNumber(row.TotalCount, locale)}</span>
                      <span className="heatmap-total-time">{row.TotalMotionSeconds > 0 ? formatMotionLength(roundSeconds(row.TotalMotionSeconds), locale, 'short') : ''}</span>
                    </td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr>
                  <td className="heatmap-name" />
                  {buckets.map((b, i) => (
                    <th key={b.BucketStartUtc} scope="col" className="heatmap-time">
                      {isLabelled(i, step) ? <span>{columnLabel(b.BucketStartUtc, rangeId, locale)}</span> : <span className="sr-only">{columnLabel(b.BucketStartUtc, rangeId, locale)}</span>}
                    </th>
                  ))}
                  <th scope="col" className="heatmap-total heatmap-total-head">
                    {t('motion.total')}
                  </th>
                </tr>
              </tfoot>
            </table>
          </div>
        ) : null}
      </div>
      {data && data.Cameras.length ? <Legend /> : null}
    </section>
  );
}

export default MotionHeatmap;
