import { useCallback, useState, type ReactElement } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { HEAT_LEVELS, MOTION_RANGES, bucketWindow, heatLevel, heatmapWindow, labelStep, motionRange, type MotionRangeId } from '@dashboard/shared/motion';
import type { EventHeatmap, EventHeatmapRow } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { AppText, EmptyState, ErrorState, LoadingState, SegmentedControl } from '@/components/ui';
import { usePaneWidth } from '@/components/ui/paneWidth';
import { describeError } from '@/data/errors';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { useQuery } from '@/data/useQuery';
import { formatDateTime, formatTime, isolate } from '@/i18n/format';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/typography';
import { columnLabel, formatMotionTime, heatStyle, isColumnLabelled } from './motionFormat';

/** Width of the camera names, which stay in place while the cells scroll. */
const NAME_WIDTH = 104;
const MIN_CELL = 18;
const ROW_HEIGHT = 44;
const LABEL_WIDTH = 46;
const GAP = 2;

/** Width of a cell: the columns fill the pane when they fit, and scroll when they would be narrower than MIN_CELL. */
export function cellWidthFor(paneWidth: number, columns: number): number {
  const room = paneWidth - NAME_WIDTH - spacing.md * 2;
  return Math.max(MIN_CELL, Math.floor(room / Math.max(1, columns)) - GAP);
}

/** Motion per camera over the last hour, day, or week. A cell with motion opens the recent motion of that time. */
export function MotionHeatmap({ range, onRange, onCell, header }: { range: MotionRangeId; onRange: (range: MotionRangeId) => void; onCell: (cameraId: string, window: { fromUtc: string; toUtc: string }) => void; header: ReactElement }) {
  const { t, i18n } = useTranslation();
  const { colors } = useTheme();
  const client = useClient();
  const paneWidth = usePaneWidth();
  // The window is taken again on every load, so that it moves with the clock.
  const loader = useCallback(() => client.getEventHeatmap(heatmapWindow(range)), [client, range]);
  const heatmap = useQuery<EventHeatmap>(loader);
  useAutoRefresh('events', () => void heatmap.refresh());
  const [pulling, setPulling] = useState(false);
  const pull = useCallback(async () => {
    setPulling(true);
    await heatmap.refresh();
    setPulling(false);
  }, [heatmap]);

  const data = heatmap.data;
  const columns = data ? data.Buckets.length : motionRange(range).bucketCount;
  const cell = cellWidthFor(paneWidth, columns);
  const step = labelStep(columns, cell + GAP, LABEL_WIDTH, motionRange(range).labelSteps);
  const locale = i18n.language;
  const span = (index: number) => {
    const b = data!.Buckets[index];
    return { from: formatDateTime(b.BucketStartUtc, locale), to: formatTime(b.BucketEndUtc, locale, false) };
  };
  const cellLabel = (row: EventHeatmapRow, index: number) => {
    const c = row.Cells[index];
    const when = span(index);
    if (!c.Count && !c.MotionSeconds) return t('motion.cellNone', { camera: isolate(row.CameraName), ...when });
    return t('motion.cell', { camera: isolate(row.CameraName), ...when, events: t('motion.events', { count: c.Count }), seconds: formatMotionTime(c.MotionSeconds, t, locale) });
  };

  let body: ReactElement;
  if (!data) {
    body = heatmap.error ? <ErrorState title={describeError(t, heatmap.error)} retryLabel={t('common.retry')} onRetry={heatmap.reload} /> : <LoadingState label={t('common.loading')} />;
  } else if (!data.Cameras.length) {
    body = <EmptyState icon="videocam-outline" title={t('cameras.none')} />;
  } else {
    body = (
      <View testID="heatmap-grid" accessibilityLabel={t('motion.heatmapLabel')} style={styles.grid}>
        <View style={{ width: NAME_WIDTH }}>
          {data.Cameras.map((row) => (
            <View key={row.CameraId} style={styles.name} accessible accessibilityLabel={isolate(row.CameraName) + ', ' + t('motion.total') + ': ' + t('motion.rowTotal', { events: t('motion.events', { count: row.TotalCount }), seconds: formatMotionTime(row.TotalMotionSeconds, t, locale) })}>
              <AppText variant="label" numberOfLines={1}>
                {row.CameraName}
              </AppText>
              <AppText variant="caption" muted numberOfLines={1} testID="heatmap-total">
                {t('motion.events', { count: row.TotalCount })}
              </AppText>
            </View>
          ))}
        </View>
        <ScrollView horizontal testID="heatmap-scroll" style={styles.scroll} contentContainerStyle={styles.scrollContent}>
          <View>
            {data.Cameras.map((row) => (
              <View key={row.CameraId} style={styles.row}>
                {row.Cells.map((c, index) => {
                  const level = heatLevel(c, data.MaxMotionSeconds);
                  const look = heatStyle(level, colors);
                  return (
                    <Pressable
                      key={index}
                      testID={'heatmap-cell-' + row.CameraId + '-' + index}
                      accessibilityRole="button"
                      accessibilityLabel={cellLabel(row, index)}
                      accessibilityState={{ disabled: level === 0 }}
                      disabled={level === 0}
                      onPress={() => {
                        const window = bucketWindow(data, index);
                        if (window) onCell(row.CameraId, window);
                      }}
                      style={[styles.cell, { width: cell }]}
                    >
                      <View style={[styles.fill, { backgroundColor: look.backgroundColor, borderColor: look.borderColor, opacity: look.opacity }]} />
                    </Pressable>
                  );
                })}
              </View>
            ))}
            <View style={styles.labels} importantForAccessibility="no-hide-descendants" accessibilityElementsHidden>
              {data.Buckets.map((b, index) => (
                <View key={index} style={{ width: cell + GAP }}>
                  {isColumnLabelled(b.BucketStartUtc, data.BucketMinutes, step) ? (
                    <AppText variant="caption" muted numberOfLines={1} style={{ width: LABEL_WIDTH }}>
                      {columnLabel(b.BucketStartUtc, range, locale)}
                    </AppText>
                  ) : null}
                </View>
              ))}
            </View>
          </View>
        </ScrollView>
      </View>
    );
  }

  return (
    <ScrollView testID="heatmap" style={{ backgroundColor: colors.background }} contentContainerStyle={styles.content} refreshControl={<RefreshControl refreshing={pulling} onRefresh={pull} tintColor={colors.primary} />}>
      {header}
      <SegmentedControl
        label={t('chart.range')}
        value={range}
        onChange={onRange}
        options={MOTION_RANGES.map((r) => ({ value: r.id, label: t('chart.ranges.' + r.id), testID: 'heatmap-range-' + r.id }))}
      />
      <AppText variant="caption" muted style={styles.help}>
        {t('motion.heatmapHelp')}
      </AppText>
      {body}
      <View style={styles.legend} testID="heatmap-legend" accessible accessibilityLabel={t('motion.legend') + ': ' + t('motion.legendNone') + ', ' + t('motion.legendLess') + ', ' + t('motion.legendMore')}>
        <AppText variant="caption" muted>
          {t('motion.legend')}
        </AppText>
        <View style={styles.legendRow}>
          <View style={[styles.swatch, heatStyle(0, colors)]} />
          <AppText variant="caption" muted>
            {t('motion.legendNone')}
          </AppText>
          <AppText variant="caption" muted style={styles.legendGap}>
            {t('motion.legendLess')}
          </AppText>
          {Array.from({ length: HEAT_LEVELS }, (_, i) => (
            <View key={i} style={[styles.swatch, heatStyle(i + 1, colors)]} />
          ))}
          <AppText variant="caption" muted>
            {t('motion.legendMore')}
          </AppText>
        </View>
      </View>
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  content: { padding: spacing.md, paddingBottom: spacing.xl },
  help: { marginBottom: spacing.md },
  grid: { flexDirection: 'row' },
  name: { height: ROW_HEIGHT, justifyContent: 'center', paddingRight: spacing.sm },
  scroll: { flex: 1 },
  scrollContent: { flexGrow: 1 },
  row: { flexDirection: 'row', height: ROW_HEIGHT, alignItems: 'center' },
  cell: { height: ROW_HEIGHT, marginRight: GAP, paddingVertical: 4 },
  fill: { flex: 1, borderRadius: radius.sm, borderWidth: 1 },
  labels: { flexDirection: 'row', marginTop: spacing.xs, overflow: 'visible' },
  legend: { marginTop: spacing.lg, gap: spacing.xs },
  legendRow: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: spacing.xs },
  legendGap: { marginLeft: spacing.md },
  swatch: { width: 18, height: 18, borderRadius: 4, borderWidth: 1 },
});
