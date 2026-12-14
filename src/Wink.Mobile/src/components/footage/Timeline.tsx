import { useEffect, useMemo, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { Gesture, GestureDetector } from 'react-native-gesture-handler';
import Animated, { cancelAnimation, Easing, ReduceMotion, useAnimatedStyle, useSharedValue, withTiming } from 'react-native-reanimated';
import { scheduleOnRN } from 'react-native-worklets';
import { useTranslation } from 'react-i18next';
import type { CameraEvent, TimeRange } from '@dashboard/shared/types';
import { AppText } from '@/components/ui';
import { formatTime } from '@/i18n/format';
import { useTheme } from '@/theme/ThemeContext';
import { HOUR, MINUTE, ZOOMS, barsFor, eventBars, ticksBetween } from './timelineMath';

interface Props {
  day: { from: number; to: number };
  spans: TimeRange[];
  events: CameraEvent[];
  /** The moment under the marker. */
  time: number;
  zoom: number;
  /** A range being chosen for a clip. */
  selection: { start: number; end: number } | null;
  /** The moment under the marker while a finger moves the strip. Null when it lets go. */
  onScrub: (time: number | null) => void;
  onSeek: (time: number) => void;
  /** A range picked by touching and holding the strip, then dragging. */
  onSelect?: (range: { start: number; end: number }) => void;
}

/**
 * The day as a strip that slides under a fixed marker. Dragging it, or tapping a place on it, goes to that moment. Touching
 * and holding it, then dragging, selects a part of the day instead. Solid stretches have video, and the marks above them
 * are motion. Screen readers get one control that steps through time.
 *
 * This is not a ScrollView: on iOS, React Native ends a press on any button when a scroll view moves, and this strip
 * moves all the time while video plays.
 */
export function Timeline({ day, spans, events, time, zoom, selection, onScrub, onSeek, onSelect }: Props) {
  const { colors } = useTheme();
  const { t, i18n } = useTranslation();
  const [width, setWidth] = useState(0);
  const [dragging, setDragging] = useState(false);
  const pxPerMs = width / (ZOOMS[zoom] * HOUR);
  const length = day.to - day.from;
  const total = length * pxPerMs;

  // Pixels of the day to the left of the marker.
  const offset = useSharedValue(0);
  const grabbed = useSharedValue(0);
  // Only what is near the marker is drawn: at the closest zoom a day is 144 screens wide. `screen` is the middle one.
  const [screen, setScreen] = useState(0);
  const view = useMemo(() => ({ from: day.from + ((screen - 1.5) * width) / (pxPerMs || 1), to: day.from + ((screen + 1.5) * width) / (pxPerMs || 1) }), [day.from, screen, width, pxPerMs]);

  const placed = Math.max(0, Math.min(length, time - day.from)) * pxPerMs;
  const middle = width ? Math.round(placed / width) : 0;
  if (!dragging && screen !== middle) setScreen(middle);
  useEffect(() => {
    if (!dragging) offset.set(placed);
  }, [dragging, placed, offset]);

  const move = (x: number) => {
    setScreen(Math.round(x / width));
    onScrub(day.from + x / pxPerMs);
  };
  const letGo = () => {
    setDragging(false);
    onScrub(null);
  };
  const finish = (x: number) => {
    letGo();
    onSeek(day.from + x / pxPerMs);
  };
  // Vertical movement stays with the page.
  const pan = Gesture.Pan()
    .activeOffsetX([-6, 6])
    .failOffsetY([-12, 12])
    .onStart(() => {
      cancelAnimation(offset);
      grabbed.set(offset.get());
      scheduleOnRN(setDragging, true);
    })
    .onUpdate((e) => {
      const x = Math.max(0, Math.min(total, grabbed.get() - e.translationX));
      offset.set(x);
      scheduleOnRN(move, x);
    })
    .onEnd((e) => {
      // It glides on a little. The target is known at once, so the time under it can show right away.
      const x = Math.max(0, Math.min(total, offset.get() - e.velocityX * GLIDE_S));
      scheduleOnRN(move, x);
      offset.set(withTiming(x, { duration: 250, easing: Easing.out(Easing.cubic), reduceMotion: ReduceMotion.System }, (done) => {
        if (done) scheduleOnRN(finish, x);
      }));
    })
    .onFinalize((_e, ended) => {
      if (!ended) scheduleOnRN(letGo);
    });
  // Touch and hold, then drag: the strip stays still and the finger marks a range. A finger that moves before the hold
  // is a normal drag.
  const anchor = useSharedValue(0);
  const pick = (from: number, to: number) => {
    if (!onSelect) return;
    const start = day.from + Math.min(from, to) / pxPerMs;
    const end = Math.min(day.to, Math.max(day.from + Math.max(from, to) / pxPerMs, start + 1000));
    onSelect({ start, end });
  };
  const hold = Gesture.Pan()
    .enabled(!!onSelect)
    .activateAfterLongPress(HOLD_MS)
    .onStart((e) => {
      const x = Math.max(0, Math.min(total, offset.get() + e.x - width / 2));
      anchor.set(x);
      scheduleOnRN(pick, x, x);
    })
    .onUpdate((e) => {
      const x = Math.max(0, Math.min(total, offset.get() + e.x - width / 2));
      scheduleOnRN(pick, anchor.get(), x);
    });
  const tap = Gesture.Tap().onEnd((e) => {
    const x = Math.max(0, Math.min(total, offset.get() + e.x - width / 2));
    scheduleOnRN(finish, x);
  });
  const slide = useAnimatedStyle(() => ({ transform: [{ translateX: width / 2 - offset.get() }] }));

  const ticks = width ? ticksBetween(Math.max(view.from, day.from), Math.min(view.to, day.to), zoom) : [];
  const video = width ? barsFor(spans, day, view, pxPerMs) : [];
  const marks = width ? eventBars(events, day, view, pxPerMs, time) : [];
  const step = zoom === 0 ? 10 * MINUTE : zoom === 1 ? 5 * MINUTE : zoom === 2 ? MINUTE : 10000;

  return (
    <View
      testID="timeline"
      accessible
      accessibilityRole="adjustable"
      accessibilityLabel={t('mobile.footage.timeline')}
      accessibilityHint={onSelect ? t('mobile.footage.selectHint') : undefined}
      accessibilityValue={{ text: formatTime(time, i18n.language) }}
      accessibilityActions={[{ name: 'increment' }, { name: 'decrement' }]}
      onAccessibilityAction={(e) => onSeek(time + (e.nativeEvent.actionName === 'increment' ? step : -step))}
      onLayout={(e) => setWidth(Math.round(e.nativeEvent.layout.width))}
      style={[styles.wrap, { backgroundColor: colors.surface, borderColor: colors.border }]}
    >
      <GestureDetector gesture={Gesture.Exclusive(hold, pan, tap)}>
        <View style={StyleSheet.absoluteFill}>
          <Animated.View pointerEvents="none" style={[styles.strip, { width: total }, slide]}>
            <View style={[styles.track, { backgroundColor: colors.track }]} />
            {video.map((b) => (
              <View key={b.key} testID="timeline-video" style={[styles.video, { left: b.left, width: b.width, backgroundColor: colors.primary }]} />
            ))}
            {marks.map((b) => (
              <View key={b.key} testID="timeline-event" style={[styles.mark, { left: b.left, width: b.width, backgroundColor: b.event.EventType === 'CameraOffline' ? colors.danger : b.event.EventType === 'Motion' ? colors.warning : colors.info }]} />
            ))}
            {selection ? (
              <View
                testID="timeline-selection"
                style={[styles.selection, { left: (selection.start - day.from) * pxPerMs, width: Math.max(2, (selection.end - selection.start) * pxPerMs), borderColor: colors.text }]}
              />
            ) : null}
            {ticks.map((tick) => (
              <View key={tick.time} style={[styles.tick, { left: (tick.time - day.from) * pxPerMs, height: tick.labelled ? 10 : 5, backgroundColor: colors.control }]} />
            ))}
            {ticks
              .filter((tick) => tick.labelled)
              .map((tick) => (
                <AppText key={tick.time} variant="caption" muted numberOfLines={1} maxFontSizeMultiplier={1.2} style={[styles.label, { left: (tick.time - day.from) * pxPerMs - 40 }]}>
                  {formatTime(tick.time, i18n.language, false)}
                </AppText>
              ))}
          </Animated.View>
        </View>
      </GestureDetector>
      <View pointerEvents="none" style={[styles.marker, { backgroundColor: colors.danger }]} />
    </View>
  );
}

/** How long a finger rests on the strip before a drag selects instead of moving it. */
const HOLD_MS = 400;
/** How far a flick carries the strip, in seconds at its speed. */
const GLIDE_S = 0.15;
const HEIGHT = 92;
const TRACK_TOP = 24;
const TRACK_HEIGHT = 32;

const styles = StyleSheet.create({
  // Time runs left to right in every language, as on a clock or a video player.
  wrap: { height: HEIGHT, borderTopWidth: StyleSheet.hairlineWidth, borderBottomWidth: StyleSheet.hairlineWidth, direction: 'ltr', overflow: 'hidden' },
  strip: { position: 'absolute', left: 0, top: 0, bottom: 0 },
  track: { position: 'absolute', left: 0, right: 0, top: TRACK_TOP, height: TRACK_HEIGHT },
  video: { position: 'absolute', top: TRACK_TOP, height: TRACK_HEIGHT },
  mark: { position: 'absolute', top: 10, height: 11, borderRadius: 2 },
  selection: { position: 'absolute', top: TRACK_TOP - 3, height: TRACK_HEIGHT + 6, borderWidth: 3, borderRadius: 4 },
  tick: { position: 'absolute', top: TRACK_TOP + TRACK_HEIGHT, width: StyleSheet.hairlineWidth * 2 },
  label: { position: 'absolute', top: TRACK_TOP + TRACK_HEIGHT + 11, width: 80, textAlign: 'center' },
  marker: { position: 'absolute', top: 4, bottom: 4, left: '50%', width: 3, marginLeft: -1.5, borderRadius: 2 },
});
