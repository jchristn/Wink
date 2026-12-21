import { router } from 'expo-router';
import { VideoView } from 'expo-video';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Platform, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { clockTime, dayKey, dayRange, timeOnDay } from '@dashboard/shared/localDay';
import { adjacentEvent, EVENT_LEAD_MS } from '@dashboard/shared/playback';
import type { Camera, Clip } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { ShareLinkSheet } from '@/components/app/ShareLinkSheet';
import { ClipPanel, type Range } from '@/components/footage/ClipPanel';
import { DayPicker } from '@/components/footage/DayPicker';
import { Timeline } from '@/components/footage/Timeline';
import { openAndroidClock, TimeSheet } from '@/components/footage/TimeSheet';
import { DEFAULT_ZOOM, ZOOMS } from '@/components/footage/timelineMath';
import { useFootagePlayer, videoFrom } from '@/components/footage/useFootagePlayer';
import { AppText, Banner, Button, EmptyState, ErrorState, Icon, IconButton, LoadingState, Screen, SelectField } from '@/components/ui';
import { QualityControl } from '@/components/video/QualityControl';
import { VideoFrame, VideoMessage } from '@/components/video/VideoFrame';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { useQuery } from '@/data/useQuery';
import { useVideoQuality } from '@/data/videoQuality';
import { formatTime } from '@/i18n/format';
import { useTheme } from '@/theme/ThemeContext';
import { MIN_TOUCH, radius, spacing } from '@/theme/typography';

/** Opening the screen without a time starts this long before the newest video ends. */
const RECENT_MS = 60000;
/** Zoom step at which a clip is wide enough to see: one hour across the screen. */
const CLIP_ZOOM = 2;

/** Review what a camera recorded at any time of any day, and save parts of it as clips. */
export function FootageScreen({ cameraId, at }: { cameraId?: string; at?: string }) {
  const { t } = useTranslation();
  const { cameras, loading, error, reload } = useHome();
  const usable = cameras.filter((c) => c.Status !== 'NeedsSignIn' || c.Id === cameraId);
  if (!usable.length) {
    return (
      <Screen scroll={false}>
        {error ? (
          <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={() => void reload()} />
        ) : loading ? (
          <LoadingState label={t('common.loading')} />
        ) : (
          <EmptyState icon="time-outline" title={t('mobile.footage.noCameras')} message={t('mobile.footage.noCamerasHelp')} actionLabel={t('mobile.footage.goLive')} onAction={() => router.navigate('/')} />
        )}
      </Screen>
    );
  }
  return <Footage cameras={usable} initialCamera={cameraId} at={at} />;
}

function Footage({ cameras, initialCamera, at }: { cameras: Camera[]; initialCamera?: string; at?: string }) {
  const { t, i18n } = useTranslation();
  const { colors } = useTheme();
  const client = useClient();
  const [chosen, setChosen] = useState(initialCamera ?? cameras[0].Id);
  const cameraId = cameras.some((c) => c.Id === chosen) ? chosen : cameras[0].Id;

  // The day on screen follows the moment that plays, so playing past midnight turns the page.
  const [day, setDay] = useState(() => dayKey(at ? new Date(at) : new Date()));
  const range = useMemo(() => dayRange(day), [day]);
  const bounds = useMemo(() => ({ from: range.from.getTime(), to: range.to.getTime() }), [range]);
  const timeline = useQuery(useCallback(() => client.getTimeline(cameraId, range.from, range.to), [client, cameraId, range]));
  const data = timeline.data?.CameraId === cameraId ? timeline.data : null;
  const current = data && new Date(data.FromUtc).getTime() === bounds.from ? data : null;
  const spans = useMemo(() => current?.Spans ?? [], [current]);
  const events = useMemo(() => current?.Events ?? [], [current]);

  const [quality, setQuality] = useVideoQuality();
  const { player, time, state, playing, muted, goTo, toggle, toggleMuted, playingQuality } = useFootagePlayer(cameraId, spans, quality);
  const [scrub, setScrub] = useState<number | null>(null);
  const [zoom, setZoom] = useState(DEFAULT_ZOOM);
  const [jumping, setJumping] = useState(false);
  const [clip, setClip] = useState<Range | null>(null);
  const [saved, setSaved] = useState(false);
  const [sharing, setSharing] = useState<Clip | null>(null);
  const view = useRef<VideoView>(null);
  const page = useRef<ScrollView>(null);
  const shown = scrub ?? time;

  const [playedDay, setPlayedDay] = useState(dayKey(time));
  if (state !== 'loading' && playedDay !== dayKey(time)) {
    setPlayedDay(dayKey(time));
    setDay(dayKey(time));
  }

  // Start once per camera and requested time, when the timeline says what there is.
  const started = useRef<string | null>(null);
  const request = cameraId + '|' + (at ?? '');
  useEffect(() => {
    if (!data || started.current === request) return;
    const first = started.current === null;
    const sameTime = !first && started.current?.split('|')[1] === (at ?? '');
    started.current = request;
    // Another camera opens at the moment that was being watched.
    if (sameTime) return void goTo(time, true, true);
    if (at) return void goTo(new Date(at).getTime(), true, true);
    const newest = data.NewestUtc ? new Date(data.NewestUtc).getTime() : Date.now();
    const oldest = data.OldestUtc ? new Date(data.OldestUtc).getTime() : newest;
    void goTo(Math.max(oldest, newest - RECENT_MS), true, true);
  }, [data, request, at, goTo, time]);

  // The search for video can finish before the timeline of a new day is there. The timeline then shows where to continue.
  useEffect(() => {
    const next = state === 'none' ? videoFrom(spans, time) : null;
    if (next !== null && next > time + 1000) void goTo(next);
  }, [state, spans, time, goTo]);

  useAutoRefresh('footage', () => void timeline.refresh(), day === dayKey(new Date()));

  const changeDay = (next: string) => {
    setDay(next);
    setPlayedDay(next);
    void goTo((timeOnDay(next, clockTime(time)) ?? dayRange(next).from).getTime());
  };
  // The video stays in view with the two ends of the clip below it, so the camera and the day step aside.
  const startClip = () => {
    setSaved(false);
    setZoom(Math.max(zoom, CLIP_ZOOM));
    page.current?.scrollTo({ y: 0 });
    setClip({ start: time - 15000, end: time + 15000 });
  };
  const jump = () => (Platform.OS === 'android' ? openAndroidClock(time, (next) => void goTo(next)) : setJumping(true));
  const before = adjacentEvent(events, time, -1);
  const after = adjacentEvent(events, time + EVENT_LEAD_MS, 1);
  const name = cameras.find((c) => c.Id === cameraId)?.Name ?? '';

  return (
    <Screen testID="footage" scrollRef={page}>
      {cameras.length > 1 && !clip ? (
        <View style={styles.field}>
          <SelectField compact testID="footage-camera" label={t('cameras.camera')} value={cameraId} options={cameras.map((c) => ({ value: c.Id, label: c.Name, description: c.Location ?? undefined }))} onChange={setChosen} closeLabel={t('common.close')} />
        </View>
      ) : null}
      {clip ? null : <DayPicker day={day} oldest={data?.OldestUtc ?? null} onChange={changeDay} />}
      <VideoFrame>
        <VideoView ref={view} player={player} style={StyleSheet.absoluteFill} contentFit="contain" nativeControls={false} accessibilityLabel={t('mobile.footage.videoOf', { name })} />
        {state === 'loading' ? <VideoMessage busy /> : null}
        {state === 'none' ? <VideoMessage icon="videocam-off-outline" text={t(data && !data.NewestUtc ? 'mobile.footage.nothingYet' : 'mobile.footage.noVideo')} /> : null}
        {state === 'error' ? (
          <VideoMessage icon="alert-circle-outline" text={t('mobile.video.failed')}>
            <Button label={t('common.retry')} onPress={() => void goTo(time, true, true)} />
          </VideoMessage>
        ) : null}
        {state === 'end' ? (
          <VideoMessage text={t('mobile.footage.caughtUp')}>
            <Button label={t('mobile.footage.goLive')} icon="videocam" onPress={() => router.navigate({ pathname: '/camera/[id]', params: { id: cameraId } })} />
          </VideoMessage>
        ) : null}
      </VideoFrame>

      <View style={styles.clock}>
        <IconButton icon={muted ? 'volume-mute-outline' : 'volume-high-outline'} label={t(muted ? 'mobile.footage.unmute' : 'mobile.footage.mute')} onPress={toggleMuted} testID="footage-mute" />
        <Pressable testID="footage-time" accessibilityRole="button" accessibilityLabel={formatTime(shown, i18n.language)} accessibilityHint={t('mobile.footage.jump')} onPress={jump} style={styles.time}>
          <AppText variant="title" style={styles.digits} maxFontSizeMultiplier={1.6}>
            {formatTime(shown, i18n.language)}
          </AppText>
          <Icon name="create-outline" size={18} color="primary" />
        </Pressable>
        <IconButton icon="expand-outline" label={t('mobile.footage.fullScreen')} onPress={() => void view.current?.enterFullscreen()} testID="footage-full" />
      </View>

      <View style={styles.controls}>
        <IconButton testID="event-previous" icon="play-skip-back" label={t('mobile.footage.previousEvent')} onPress={() => before && void goTo(new Date(before.StartUtc).getTime() - EVENT_LEAD_MS)} disabled={!before} />
        <SkipButton testID="back-10" forward={false} label={t('mobile.footage.back')} onPress={() => void goTo(time - 10000, playing)} />
        <Pressable testID="play" accessibilityRole="button" accessibilityLabel={t(playing ? 'mobile.footage.pause' : 'mobile.footage.play')} onPress={toggle} style={({ pressed }) => [styles.play, { backgroundColor: colors.primary, opacity: pressed ? 0.8 : 1 }]}>
          <Icon name={playing ? 'pause' : 'play'} size={30} color="primaryText" />
        </Pressable>
        <SkipButton testID="forward-10" forward label={t('mobile.footage.forward')} onPress={() => void goTo(time + 10000, playing)} />
        <IconButton testID="event-next" icon="play-skip-forward" label={t('mobile.footage.nextEvent')} onPress={() => after && void goTo(new Date(after.StartUtc).getTime() - EVENT_LEAD_MS)} disabled={!after} />
      </View>

      <QualityControl value={quality} onChange={setQuality} playing={playingQuality} />

      <Timeline
        day={bounds}
        spans={spans}
        events={events}
        time={time}
        zoom={zoom}
        selection={clip}
        onScrub={setScrub}
        onSeek={(next) => void goTo(next, playing || state !== 'ready')}
        onSelect={(range) => {
          setSaved(false);
          setClip(range);
        }}
      />
      <View style={styles.legend}>
        <View style={styles.keys}>
          <Key color={colors.primary} label={t('mobile.footage.recorded')} />
          <Key color={colors.warning} label={t('mobile.eventType.Motion')} />
        </View>
        <IconButton testID="zoom-out" icon="remove-circle-outline" label={t('mobile.footage.zoomOut')} onPress={() => setZoom(zoom - 1)} disabled={zoom === 0} />
        <IconButton testID="zoom-in" icon="add-circle-outline" label={t('mobile.footage.zoomIn')} onPress={() => setZoom(zoom + 1)} disabled={zoom === ZOOMS.length - 1} />
      </View>

      <View style={styles.notice}>
        <ErrorBanner error={timeline.error} onRetry={() => void timeline.reload()} />
        {saved ? <Banner testID="clip-saved" tone="info" title={t('mobile.clip.saved')} message={t('mobile.clip.savedHelp')} actionLabel={t('mobile.clip.open')} onAction={() => router.navigate('/clips')} onDismiss={() => setSaved(false)} dismissLabel={t('common.dismiss')} /> : null}
      </View>
      {clip ? (
        <ClipPanel
          cameraId={cameraId}
          time={time}
          range={clip}
          spans={spans}
          onChange={setClip}
          onClose={() => setClip(null)}
          onSaved={() => {
            setClip(null);
            setSaved(true);
          }}
          onShare={(made) => {
            setClip(null);
            setSharing(made);
          }}
        />
      ) : (
        <View style={styles.field}>
          <Button testID="clip-new" label={t('mobile.clip.new')} icon="cut-outline" variant="secondary" onPress={startClip} disabled={!spans.length} />
          <AppText variant="caption" muted style={styles.hint}>
            {t('mobile.footage.selectHint')}
          </AppText>
        </View>
      )}
      {sharing ? <ShareLinkSheet clip={sharing} onClose={() => setSharing(null)} /> : null}
      <TimeSheet open={jumping} time={time} onClose={() => setJumping(false)} onPick={(next) => void goTo(next)} />
    </Screen>
  );
}

/** What a color on the timeline means. */
function Key({ color, label }: { color: string; label: string }) {
  return (
    <View style={styles.key}>
      <View style={[styles.swatch, { backgroundColor: color }]} />
      <AppText variant="caption" muted maxFontSizeMultiplier={1.6}>
        {label}
      </AppText>
    </View>
  );
}

/** Size of the skip icons. */
const SKIP_ICON = 34;

/**
 * The circle of the Ionicons "refresh" glyph is centered at (256, 294) in its 512 x 512 design, below the middle of the
 * icon, to leave room for the arrow. The "10" is moved down by the same share of the icon size so it sits in the circle.
 */
const SKIP_CIRCLE_OFFSET = (SKIP_ICON * (294 - 256)) / 512;

/** Ten seconds back or forward. */
function SkipButton({ forward, label, onPress, testID }: { forward: boolean; label: string; onPress: () => void; testID: string }) {
  return (
    <Pressable testID={testID} accessibilityRole="button" accessibilityLabel={label} onPress={onPress} style={({ pressed }) => [styles.skip, { opacity: pressed ? 0.6 : 1 }]}>
      <View style={forward ? null : styles.mirrored}>
        <Icon name="refresh" size={SKIP_ICON} color="primary" />
      </View>
      <View pointerEvents="none" style={styles.tenBox}>
        <AppText variant="caption" color="primary" maxFontSizeMultiplier={1.2} style={styles.ten}>
          10
        </AppText>
      </View>
    </Pressable>
  );
}

const styles = StyleSheet.create({
  field: { paddingHorizontal: spacing.lg },
  clock: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', paddingHorizontal: spacing.sm, paddingTop: spacing.sm },
  time: { flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: spacing.sm, minHeight: MIN_TOUCH, flexShrink: 1 },
  digits: { fontVariant: ['tabular-nums'] },
  // The order of player controls does not change with the reading direction.
  controls: { flexDirection: 'row', alignItems: 'center', justifyContent: 'center', gap: spacing.lg, paddingVertical: spacing.sm, direction: 'ltr' },
  play: { width: 64, height: 64, borderRadius: radius.pill, alignItems: 'center', justifyContent: 'center' },
  skip: { minWidth: MIN_TOUCH, minHeight: MIN_TOUCH, alignItems: 'center', justifyContent: 'center' },
  mirrored: { transform: [{ scaleX: -1 }] },
  tenBox: { position: 'absolute', top: 0, bottom: 0, left: 0, right: 0, alignItems: 'center', justifyContent: 'center', transform: [{ translateY: SKIP_CIRCLE_OFFSET }] },
  ten: { fontSize: 10, lineHeight: 12, fontWeight: '700', textAlign: 'center', includeFontPadding: false, textAlignVertical: 'center' },
  legend: { flexDirection: 'row', alignItems: 'center', paddingLeft: spacing.lg, paddingRight: spacing.xs },
  keys: { flex: 1, flexDirection: 'row', flexWrap: 'wrap', columnGap: spacing.md },
  key: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs },
  swatch: { width: 14, height: 10, borderRadius: 2 },
  notice: { marginTop: spacing.sm },
  hint: { marginTop: spacing.sm, textAlign: 'center' },
});
