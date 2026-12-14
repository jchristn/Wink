import { useCallback, useMemo, useState, type ReactElement } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { TIMELINE_RANGES, eventSpan, rowsByCamera, timelineRange, timelineTicks, timelineWindow, type TimelineRangeId } from '@dashboard/shared/eventTimeline';
import type { CameraEvent, Page } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { AppText, EmptyState, ErrorState, LoadingState, SegmentedControl } from '@/components/ui';
import { usePaneWidth } from '@/components/ui/paneWidth';
import { useHome } from '@/data/HomeContext';
import { describeError } from '@/data/errors';
import { usePolling } from '@/data/usePolling';
import { useQuery } from '@/data/useQuery';
import { formatDateTime, formatTime, isolate } from '@/i18n/format';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/typography';

const REFRESH_MS = 30000;
const PAGE = 1000;
const MAX_PAGES = 5;
/** Width of the camera names beside the rows. */
const NAME_WIDTH = 96;
const ROW_HEIGHT = 36;
const LABEL_WIDTH = 64;

interface Loaded {
  from: number;
  to: number;
  events: CameraEvent[];
}

/**
 * Events of every camera over the last hour, day, or week: a row per camera, time across, and a mark for each event in
 * one colour when it needs review and another once reviewed. A mark opens the event.
 */
export function EventTimeline({ range, onRange, onOpen, header }: { range: TimelineRangeId; onRange: (range: TimelineRangeId) => void; onOpen: (id: string) => void; header: ReactElement }) {
  const { t, i18n } = useTranslation();
  const { colors } = useTheme();
  const client = useClient();
  const { cameras } = useHome();
  const paneWidth = usePaneWidth();
  const locale = i18n.language;

  // The window is taken again on every load, so that it moves with the clock.
  const loader = useCallback(async (): Promise<Loaded> => {
    const window = timelineWindow(range);
    const events: CameraEvent[] = [];
    let token: string | null = null;
    for (let page = 0; page < MAX_PAGES; page += 1) {
      const result: Page<CameraEvent> = await client.list<CameraEvent>('events', { fromUtc: new Date(window.from), toUtc: new Date(window.to), maxResults: PAGE, continuationToken: token });
      events.push(...result.items);
      if (result.endOfResults || !result.continuationToken) break;
      token = result.continuationToken;
    }
    return { ...window, events: events.filter((e) => e.EventType !== 'CameraDiscovered') };
  }, [client, range]);
  const query = useQuery<Loaded>(loader);
  usePolling(query.refresh, REFRESH_MS);
  const [pulling, setPulling] = useState(false);
  const pull = useCallback(async () => {
    setPulling(true);
    await query.refresh();
    setPulling(false);
  }, [query]);

  const data = query.data;
  const rows = useMemo(() => (data ? rowsByCamera(cameras ?? [], data.events) : []), [cameras, data]);
  const step = timelineRange(range);
  const ticks = useMemo(() => (data ? timelineTicks(data.from, data.to, step.tickMs) : []), [data, step.tickMs]);
  // Label only as many ticks as fit across the track.
  const track = Math.max(120, paneWidth - NAME_WIDTH - spacing.md * 3);
  const every = Math.max(1, Math.ceil((ticks.length * (LABEL_WIDTH + 4)) / track));
  const toReview = data ? data.events.filter((e) => !e.Acknowledged).length : 0;
  // Whole hours need no minutes: "6 PM" fits where "6:00 PM" does not.
  const tickLabel = (at: number) =>
    range === 'week' ? new Date(at).toLocaleDateString(locale, { weekday: 'short', day: 'numeric' }) : range === 'day' ? new Date(at).toLocaleTimeString(locale, { hour: 'numeric' }) : formatTime(at, locale, false);
  const markLabel = (e: CameraEvent, name: string) =>
    t('timeline.mark', { type: t('enums.eventType.' + e.EventType), camera: isolate(name), time: formatDateTime(e.StartUtc, locale), status: e.Acknowledged ? t('events.reviewed') : t('timeline.notReviewed') });

  let body: ReactElement;
  if (!data) {
    body = query.error ? <ErrorState title={describeError(t, query.error)} retryLabel={t('common.retry')} onRetry={query.reload} /> : <LoadingState label={t('common.loading')} />;
  } else if (!rows.length) {
    body = <EmptyState icon="videocam-outline" title={t('timeline.empty')} />;
  } else {
    body = (
      <View testID="timeline-chart" accessibilityLabel={t('timeline.label')}>
        {rows.map((row) => (
          <View key={row.id} style={styles.row}>
            <AppText variant="label" numberOfLines={1} style={styles.name}>
              {row.name}
            </AppText>
            <View style={[styles.track, { backgroundColor: colors.surfaceRaised, borderColor: colors.border }]}>
              {ticks.map((tick) => (
                <View key={tick.time} pointerEvents="none" style={[styles.grid, { left: `${tick.percent}%`, backgroundColor: colors.border }]} />
              ))}
              {row.events.map((e) => {
                const span = eventSpan(e, data.from, data.to, 1);
                return (
                  <Pressable
                    key={e.Id}
                    testID={'timeline-mark-' + e.Id}
                    accessibilityRole="button"
                    accessibilityLabel={markLabel(e, row.name)}
                    hitSlop={{ top: 6, bottom: 6, left: 3, right: 3 }}
                    onPress={() => onOpen(e.Id)}
                    style={[styles.mark, { left: `${span.left}%`, width: `${span.width}%`, backgroundColor: e.Acknowledged ? colors.primary : colors.warning, opacity: e.Acknowledged ? 0.5 : 1 }]}
                  />
                );
              })}
            </View>
          </View>
        ))}
        <View style={styles.row} importantForAccessibility="no-hide-descendants" accessibilityElementsHidden>
          <View style={styles.name} />
          <View style={styles.axis}>
            {ticks.map((tick, index) =>
              index % every === 0 ? (
                <AppText key={tick.time} variant="caption" muted numberOfLines={1} style={[styles.tick, { left: `${tick.percent}%` }]}>
                  {tickLabel(tick.time)}
                </AppText>
              ) : null
            )}
          </View>
        </View>
      </View>
    );
  }

  return (
    <ScrollView testID="timeline" style={{ backgroundColor: colors.background }} contentContainerStyle={styles.content} refreshControl={<RefreshControl refreshing={pulling} onRefresh={pull} tintColor={colors.primary} />}>
      {header}
      <SegmentedControl
        label={t('chart.range')}
        value={range}
        onChange={onRange}
        options={TIMELINE_RANGES.map((r) => ({ value: r.id, label: t('chart.ranges.' + r.id), testID: 'timeline-range-' + r.id }))}
      />
      <View style={styles.legend} accessible accessibilityLabel={t('timeline.notReviewed') + ', ' + t('events.reviewed') + (data ? ', ' + t('timeline.toReview', { count: toReview }) : '')}>
        <View style={[styles.swatch, { backgroundColor: colors.warning }]} />
        <AppText variant="caption" muted>
          {t('timeline.notReviewed')}
        </AppText>
        <View style={[styles.swatch, styles.legendGap, { backgroundColor: colors.primary, opacity: 0.5 }]} />
        <AppText variant="caption" muted>
          {t('events.reviewed')}
        </AppText>
        {data ? (
          <AppText variant="caption" muted style={styles.count} testID="timeline-to-review">
            {t('timeline.toReview', { count: toReview })}
          </AppText>
        ) : null}
      </View>
      {body}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  content: { padding: spacing.md, paddingBottom: spacing.xl },
  legend: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: spacing.xs, marginVertical: spacing.md },
  legendGap: { marginLeft: spacing.md },
  count: { marginLeft: 'auto' },
  swatch: { width: 14, height: 10, borderRadius: 3 },
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, marginBottom: 6 },
  name: { width: NAME_WIDTH },
  track: { flex: 1, height: ROW_HEIGHT, borderRadius: radius.sm, borderWidth: StyleSheet.hairlineWidth, overflow: 'hidden' },
  grid: { position: 'absolute', top: 0, bottom: 0, width: StyleSheet.hairlineWidth },
  mark: { position: 'absolute', top: 6, bottom: 6, minWidth: 4, borderRadius: 2 },
  axis: { flex: 1, height: 18 },
  tick: { position: 'absolute', top: 0, width: LABEL_WIDTH, marginLeft: -LABEL_WIDTH / 2, textAlign: 'center' },
});
