import { useCallback, useEffect, useMemo, useRef, useState, type ReactElement } from 'react';
import { Pressable, RefreshControl, ScrollView, StyleSheet, View, type NativeScrollEvent, type NativeSyntheticEvent } from 'react-native';
import { Gesture, GestureDetector, ScrollView as GestureScrollView } from 'react-native-gesture-handler';
import { useSharedValue } from 'react-native-reanimated';
import { useTranslation } from 'react-i18next';
import { TIMELINE_RANGES, eventSpan, rowsByCamera, timelineTicks, timelineWindow, type TimelineRangeId } from '@dashboard/shared/eventTimeline';
import type { CameraEvent, Page } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { useEventActions } from '@/components/app/useEventActions';
import { ActionSheet, AppText, EmptyState, ErrorState, IconButton, LoadingState, SegmentedControl } from '@/components/ui';
import { usePaneWidth } from '@/components/ui/paneWidth';
import { useHome } from '@/data/HomeContext';
import { describeError } from '@/data/errors';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { useQuery } from '@/data/useQuery';
import { formatDateTime, formatTime, isolate } from '@/i18n/format';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/typography';

const PAGE = 1000;
const MAX_PAGES = 5;
/** Width of the camera names beside the rows. */
const NAME_WIDTH = 96;
const ROW_HEIGHT = 36;
const ROW_GAP = 6;
const LABEL_WIDTH = 64;
const MIN_ZOOM = 1;
const MAX_ZOOM = 24;
const MINUTE = 60000;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
/** Steps between time labels, smallest first: the first one whose labels do not touch is used. */
const TICK_STEPS = [5, 10, 15, 30, 60, 120, 180, 360, 720, 1440].map((m) => m * MINUTE);

interface Loaded {
  from: number;
  to: number;
  events: CameraEvent[];
}

const clampZoom = (zoom: number) => Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, zoom));

/**
 * Events of every camera over the last hour, day, or week: a row per camera, time across, and a mark for each event in
 * one colour when it needs review and another once reviewed. Pinch to zoom in on time; a mark opens the event, and
 * touching and holding it offers view, review, and delete.
 */
export function EventTimeline({ range, onRange, onOpen, onChanged, header }: {
  range: TimelineRangeId;
  onRange: (range: TimelineRangeId) => void;
  onOpen: (id: string) => void;
  /** After an event was reviewed (the event) or deleted (null, with its id). */
  onChanged?: (event: CameraEvent | null, id: string) => void;
  header: ReactElement;
}) {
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
  useAutoRefresh('events', () => void query.refresh());
  const [pulling, setPulling] = useState(false);
  const pull = useCallback(async () => {
    setPulling(true);
    await query.refresh();
    setPulling(false);
  }, [query]);

  // Review and delete change the marks at once, before the next refresh.
  const { setData } = query;
  const changed = useCallback(
    (event: CameraEvent | null, id: string) => {
      setData((d) => (d ? { ...d, events: event ? d.events.map((e) => (e.Id === id ? { ...e, ...event } : e)) : d.events.filter((e) => e.Id !== id) } : d));
      onChanged?.(event, id);
    },
    [setData, onChanged]
  );
  const actions = useEventActions(onOpen, changed);
  const [held, setHeld] = useState<CameraEvent | null>(null);

  // Zoom: the track is this many times the width of the pane, and scrolls sideways.
  const [zoom, setZoom] = useState(1);
  const scroller = useRef<GestureScrollView>(null);
  // Where the track is scrolled, where to scroll once a zoom is drawn, and where a pinch started: they change on every
  // frame, so they are not React state.
  const scrolled = useSharedValue(0);
  const pending = useSharedValue(-1);
  const pinchZoom = useSharedValue(1);
  const pinchFocal = useSharedValue(0);
  const base = Math.max(120, paneWidth - NAME_WIDTH - spacing.md * 3);
  const width = base * zoom;
  const zoomTo = useCallback((next: number, focal: number) => {
    setZoom((current) => {
      const value = clampZoom(next);
      if (Math.abs(value - current) < 0.02) return current;
      // Keep the moment under the fingers in place, once the track has its new width.
      const x = Math.max(0, ((scrolled.get() + focal) * value) / current - focal);
      scrolled.set(x);
      pending.set(x);
      return value;
    });
  }, [scrolled, pending]);
  useEffect(() => {
    const x = pending.get();
    if (x < 0) return;
    scroller.current?.scrollTo({ x, animated: false });
    pending.set(-1);
  }, [zoom, pending]);
  const pinch = Gesture.Pinch()
    .runOnJS(true)
    .onStart((e) => {
      pinchZoom.set(zoom);
      pinchFocal.set(e.focalX - scrolled.get());
    })
    .onUpdate((e) => zoomTo(pinchZoom.get() * e.scale, pinchFocal.get()));
  const onScroll = (e: NativeSyntheticEvent<NativeScrollEvent>) => {
    scrolled.set(e.nativeEvent.contentOffset.x);
  };

  const data = query.data;
  const rows = useMemo(() => (data ? rowsByCamera(cameras ?? [], data.events) : []), [cameras, data]);
  // Labels get closer together as the timeline grows: the smallest step whose labels fit.
  const tickMs = data ? (TICK_STEPS.find((step) => (step / (data.to - data.from)) * width >= LABEL_WIDTH + 8) ?? DAY) : HOUR;
  const ticks = useMemo(() => (data ? timelineTicks(data.from, data.to, tickMs) : []), [data, tickMs]);
  const toReview = data ? data.events.filter((e) => !e.Acknowledged).length : 0;
  const dayLabel = (at: number) => new Date(at).toLocaleDateString(locale, { weekday: 'short', day: 'numeric' });
  // Days show their name; whole hours need no minutes, so "6 PM" fits where "6:00 PM" does not.
  const tickLabel = (at: number) => {
    if (tickMs >= DAY || (tickMs >= HOUR && new Date(at).getHours() === 0)) return dayLabel(at);
    if (tickMs % HOUR === 0) return new Date(at).toLocaleTimeString(locale, { hour: 'numeric' });
    return formatTime(at, locale, false);
  };
  const markLabel = (e: CameraEvent, name: string) =>
    t('timeline.mark', { type: t('enums.eventType.' + e.EventType), camera: isolate(name), time: formatDateTime(e.StartUtc, locale), status: e.Acknowledged ? t('events.reviewed') : t('timeline.notReviewed') });
  const nameOf = (id: string) => rows.find((r) => r.id === id)?.name ?? id;

  let body: ReactElement;
  if (!data) {
    body = query.error ? <ErrorState title={describeError(t, query.error)} retryLabel={t('common.retry')} onRetry={query.reload} /> : <LoadingState label={t('common.loading')} />;
  } else if (!rows.length) {
    body = <EmptyState icon="videocam-outline" title={t('timeline.empty')} />;
  } else {
    body = (
      <View testID="timeline-chart" accessibilityLabel={t('timeline.label')} style={styles.chart}>
        <View style={{ width: NAME_WIDTH }}>
          {rows.map((row) => (
            <AppText key={row.id} variant="label" numberOfLines={1} style={styles.name}>
              {row.name}
            </AppText>
          ))}
        </View>
        <GestureDetector gesture={pinch}>
          <GestureScrollView ref={scroller} horizontal testID="timeline-scroll" onScroll={onScroll} scrollEventThrottle={32} showsHorizontalScrollIndicator={zoom > 1} style={styles.scroll}>
            <View style={{ width }}>
              {rows.map((row) => (
                <View key={row.id} style={[styles.track, { backgroundColor: colors.surfaceRaised, borderColor: colors.border }]}>
                  {ticks.map((tick) => (
                    <View key={tick.time} pointerEvents="none" style={[styles.grid, { left: `${tick.percent}%`, backgroundColor: colors.border }]} />
                  ))}
                  {row.events.map((e) => {
                    const span = eventSpan(e, data.from, data.to, 400 / width);
                    const buttons = actions.swipe(e);
                    return (
                      <Pressable
                        key={e.Id}
                        testID={'timeline-mark-' + e.Id}
                        accessibilityRole="button"
                        accessibilityLabel={markLabel(e, row.name)}
                        accessibilityHint={t('mobile.timeline.holdHint')}
                        accessibilityActions={buttons.map((b) => ({ name: b.name, label: b.label }))}
                        onAccessibilityAction={(event) => buttons.find((b) => b.name === event.nativeEvent.actionName)?.onPress()}
                        hitSlop={{ top: 6, bottom: 6, left: 3, right: 3 }}
                        delayLongPress={350}
                        onPress={() => onOpen(e.Id)}
                        onLongPress={() => setHeld(e)}
                        style={[styles.mark, { left: `${span.left}%`, width: `${span.width}%`, backgroundColor: e.Acknowledged ? colors.primary : colors.warning, opacity: e.Acknowledged ? 0.5 : 1 }]}
                      />
                    );
                  })}
                </View>
              ))}
              <View style={styles.axis} importantForAccessibility="no-hide-descendants" accessibilityElementsHidden>
                {ticks.map((tick) => (
                  <AppText key={tick.time} variant="caption" muted numberOfLines={1} style={[styles.tick, { left: `${tick.percent}%` }]}>
                    {tickLabel(tick.time)}
                  </AppText>
                ))}
              </View>
            </View>
          </GestureScrollView>
        </GestureDetector>
      </View>
    );
  }

  return (
    <ScrollView testID="timeline" style={{ backgroundColor: colors.background }} contentContainerStyle={styles.content} refreshControl={<RefreshControl refreshing={pulling} onRefresh={pull} tintColor={colors.primary} />}>
      {header}
      <ErrorBanner error={actions.error} onDismiss={actions.clearError} />
      <SegmentedControl
        label={t('chart.range')}
        value={range}
        onChange={(next) => {
          setZoom(1);
          scrolled.set(0);
          onRange(next);
        }}
        options={TIMELINE_RANGES.map((r) => ({ value: r.id, label: t('chart.ranges.' + r.id), testID: 'timeline-range-' + r.id }))}
      />
      <View style={styles.legend}>
        <View style={styles.legendItems} accessible accessibilityLabel={t('timeline.notReviewed') + ', ' + t('events.reviewed')}>
          <View style={[styles.swatch, { backgroundColor: colors.warning }]} />
          <AppText variant="caption" muted>
            {t('timeline.notReviewed')}
          </AppText>
          <View style={[styles.swatch, styles.legendGap, { backgroundColor: colors.primary, opacity: 0.5 }]} />
          <AppText variant="caption" muted>
            {t('events.reviewed')}
          </AppText>
        </View>
        <IconButton testID="timeline-zoom-out" icon="remove" label={t('mobile.timeline.zoomOut')} onPress={() => zoomTo(zoom / 2, base / 2)} disabled={zoom <= MIN_ZOOM} />
        <IconButton testID="timeline-zoom-in" icon="add" label={t('mobile.timeline.zoomIn')} onPress={() => zoomTo(zoom * 2, base / 2)} disabled={zoom >= MAX_ZOOM} />
      </View>
      {data ? (
        <AppText variant="caption" muted style={styles.help} testID="timeline-to-review">
          {t('timeline.toReview', { count: toReview }) + '. ' + t('mobile.timeline.help')}
        </AppText>
      ) : null}
      {body}
      <ActionSheet
        open={!!held}
        testID="timeline-actions"
        title={held ? t('enums.eventType.' + held.EventType) + ', ' + nameOf(held.CameraId) + ', ' + formatDateTime(held.StartUtc, locale) : ''}
        actions={held ? actions.sheet(held) : []}
        onClose={() => setHeld(null)}
        closeLabel={t('common.close')}
      />
      {actions.dialog}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  content: { padding: spacing.md, paddingBottom: spacing.xl },
  legend: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs, marginTop: spacing.sm },
  legendItems: { flexDirection: 'row', alignItems: 'center', flexWrap: 'wrap', gap: spacing.xs, flex: 1 },
  legendGap: { marginLeft: spacing.md },
  help: { marginBottom: spacing.md },
  swatch: { width: 14, height: 10, borderRadius: 3 },
  chart: { flexDirection: 'row' },
  name: { height: ROW_HEIGHT, marginBottom: ROW_GAP, lineHeight: ROW_HEIGHT, paddingRight: spacing.sm },
  scroll: { flex: 1 },
  track: { height: ROW_HEIGHT, marginBottom: ROW_GAP, borderRadius: radius.sm, borderWidth: StyleSheet.hairlineWidth, overflow: 'hidden' },
  grid: { position: 'absolute', top: 0, bottom: 0, width: StyleSheet.hairlineWidth },
  mark: { position: 'absolute', top: 6, bottom: 6, minWidth: 4, borderRadius: 2 },
  axis: { height: 18 },
  tick: { position: 'absolute', top: 0, width: LABEL_WIDTH, marginLeft: -LABEL_WIDTH / 2, textAlign: 'center' },
});
