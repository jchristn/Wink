import { router } from 'expo-router';
import { useCallback } from 'react';
import { Image, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { EVENT_ICONS } from '@/components/app/badges';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { AppText, Button, ErrorState, Icon, KeyValueRow, LoadingState, Screen, Section } from '@/components/ui';
import { VideoFrame } from '@/components/video/VideoFrame';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { useAction } from '@/data/useAction';
import { useQuery } from '@/data/useQuery';
import { formatDateTime, formatLength, joinIsolated } from '@/i18n/format';
import { openFootage } from '@/navigation/openFootage';
import { spacing } from '@/theme/typography';

/** Footage opens this long before the event, to show what led up to it. */
const LEAD_MS = 5000;

/** One event: its picture and description, the way to its video, and the review mark. */
export function EventDetail({ id, onChanged }: { id: string; onChanged?: () => void }) {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { nameOf, refresh } = useHome();
  const { data: event, error, reload, setData } = useQuery(useCallback(() => client.get<CameraEvent>('events', id), [client, id]));
  const action = useAction();

  if (!event) return <Screen>{error ? <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={() => void reload()} /> : <LoadingState label={t('common.loading')} />}</Screen>;

  const review = () =>
    action.run(async () => {
      setData(await client.acknowledgeEvent(event.Id, !event.Acknowledged));
      onChanged?.();
      void refresh();
    });
  const watch = () => openFootage(event.CameraId, new Date(new Date(event.StartUtc).getTime() - LEAD_MS));
  const look = EVENT_ICONS[event.EventType] ?? EVENT_ICONS.Motion;
  const name = nameOf(event.CameraId);
  const length = event.EndUtc ? new Date(event.EndUtc).getTime() - new Date(event.StartUtc).getTime() : 0;

  return (
    <Screen testID="event">
      {event.SnapshotUrl ? (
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
        {event.EventType === 'Motion' ? <Button testID="watch-event" label={t('mobile.events.watch')} icon="play" onPress={watch} /> : null}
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
  actions: { paddingHorizontal: spacing.lg, marginBottom: spacing.lg },
});
