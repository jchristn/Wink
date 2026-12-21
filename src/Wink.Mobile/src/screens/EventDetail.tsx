import { router } from 'expo-router';
import { useCallback, useState } from 'react';
import { Image, Pressable, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { eventRange } from '@dashboard/shared/playback';
import type { StreamQuality } from '@dashboard/shared/quality';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { EVENT_ICONS } from '@/components/app/badges';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { AppText, Button, ErrorState, Icon, KeyValueRow, LoadingState, Screen, Section } from '@/components/ui';
import { EventVideo } from '@/components/video/EventVideo';
import { QualityControl } from '@/components/video/QualityControl';
import { VideoFrame } from '@/components/video/VideoFrame';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { useAction } from '@/data/useAction';
import { useQuery } from '@/data/useQuery';
import { useVideoQuality } from '@/data/videoQuality';
import { formatDateTime, formatLength, joinIsolated } from '@/i18n/format';
import { openFootage } from '@/navigation/openFootage';
import { useTheme } from '@/theme/ThemeContext';
import { spacing } from '@/theme/typography';

/** One event: its picture, which plays its video when tapped, its description, and the review mark. */
export function EventDetail({ id, onChanged }: { id: string; onChanged?: () => void }) {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { nameOf, refresh } = useHome();
  const { data: event, error, reload, refresh: refreshEvent, setData } = useQuery(useCallback(() => client.get<CameraEvent>('events', id), [client, id]));
  useAutoRefresh('event', () => void refreshEvent());
  const action = useAction();
  const { colors } = useTheme();
  const [playing, setPlaying] = useState(false);
  const [quality, setQuality] = useVideoQuality();
  const [playingQuality, setPlayingQuality] = useState<StreamQuality | null>(null);

  if (!event) return <Screen>{error ? <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={() => void reload()} /> : <LoadingState label={t('common.loading')} />}</Screen>;

  const review = () =>
    action.run(async () => {
      const done = !event.Acknowledged;
      setData(await client.acknowledgeEvent(event.Id, done));
      onChanged?.();
      void refresh();
      // Reviewed means seen: go back to the list or timeline it was opened from.
      if (done && router.canGoBack()) router.back();
    });
  const watch = () => openFootage(event.CameraId, eventRange(event).from);
  const look = EVENT_ICONS[event.EventType] ?? EVENT_ICONS.Motion;
  const name = nameOf(event.CameraId);
  const length = event.EndUtc ? new Date(event.EndUtc).getTime() - new Date(event.StartUtc).getTime() : 0;

  return (
    <Screen testID="event">
      {event.EventType === 'Motion' ? (
        <View style={styles.picture}>
          <VideoFrame testID="event-video">
            {playing ? (
              <EventVideo event={event} label={t('footage.videoOf', { name })} onQuality={setPlayingQuality} />
            ) : (
              <Pressable testID="event-play" accessibilityRole="button" accessibilityLabel={t('mobile.events.play')} accessibilityHint={t('events.snapshotOf', { name })} onPress={() => setPlaying(true)} style={StyleSheet.absoluteFill}>
                {event.SnapshotUrl ? <Image source={{ uri: client.mediaUrl(event.SnapshotUrl) }} style={StyleSheet.absoluteFill} resizeMode="contain" accessible={false} /> : null}
                <View style={styles.playWrap} pointerEvents="none">
                  <View style={[styles.play, { backgroundColor: colors.overlay }]}>
                    <Icon name="play" size={34} color="videoText" />
                  </View>
                </View>
              </Pressable>
            )}
          </VideoFrame>
          {playing ? <QualityControl value={quality} onChange={setQuality} playing={playingQuality} /> : null}
        </View>
      ) : event.SnapshotUrl ? (
        <View style={styles.picture}>
          <VideoFrame>
            <Image source={{ uri: client.mediaUrl(event.SnapshotUrl) }} style={StyleSheet.absoluteFill} resizeMode="contain" accessibilityLabel={t('events.snapshotOf', { name })} />
          </VideoFrame>
        </View>
      ) : null}
      <View style={styles.head}>
        <View style={styles.type}>
          <Icon name={look.icon} color={look.color} />
          <AppText variant="heading" accessibilityRole="header">
            {t('mobile.eventType.' + event.EventType)}
          </AppText>
        </View>
        <AppText muted>
          {joinIsolated([name, formatDateTime(event.StartUtc, i18n.language)])}
        </AppText>
        {event.Summary ? <AppText>{event.Summary}</AppText> : null}
      </View>
      <ErrorBanner error={action.error} onDismiss={action.clear} />
      <View style={styles.actions}>
        {event.EventType === 'Motion' ? <Button testID="watch-event" label={t('mobile.events.openFootage')} icon="time-outline" variant="secondary" onPress={watch} /> : null}
        <Button testID="review-event" label={t(event.Acknowledged ? 'events.unreview' : 'events.review')} icon={event.Acknowledged ? 'arrow-undo-outline' : 'checkmark'} variant="secondary" onPress={() => void review()} busy={action.busy} />
      </View>
      <Section>
        <KeyValueRow label={t('cameras.camera')} value={name} onPress={() => router.navigate({ pathname: '/camera/[id]', params: { id: event.CameraId } })} />
        {length > 0 ? <KeyValueRow label={t('events.length')} value={formatLength(length)} /> : null}
        {event.Message ? <KeyValueRow label={t('events.message')} value={event.Message} /> : null}
        {event.Acknowledged && event.AcknowledgedUtc ? <KeyValueRow label={t('events.reviewed')} value={t('events.reviewedBy', { name: event.AcknowledgedBy ?? '', time: formatDateTime(event.AcknowledgedUtc, i18n.language) })} /> : null}
      </Section>
    </Screen>
  );
}

const styles = StyleSheet.create({
  picture: { marginTop: -spacing.lg },
  head: { padding: spacing.lg, gap: spacing.xs },
  type: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm },
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm, paddingHorizontal: spacing.lg, marginBottom: spacing.lg },
  playWrap: { position: 'absolute', top: 0, bottom: 0, left: 0, right: 0, alignItems: 'center', justifyContent: 'center' },
  play: { width: 64, height: 64, borderRadius: 32, alignItems: 'center', justifyContent: 'center', paddingLeft: 4 },
});
