import { Stack, useLocalSearchParams } from 'expo-router';
import { useCallback, useState } from 'react';
import { Image, ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { CameraEvent } from '@dashboard/shared/types';
import { useAuth, useClient } from '@/auth/AuthContext';
import { Button, Label, ListState } from '@/components/ui';
import { useCameras } from '@/data/CamerasContext';
import { describeError } from '@/data/errors';
import { useQuery } from '@/data/useQuery';
import { formatDateTime } from '@/i18n/format';

/** One event: snapshot, description, and review. */
export default function EventScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { can } = useAuth();
  const { nameOf } = useCameras();
  const { data: event, error, loading, reload, setData } = useQuery(useCallback(() => client.get<CameraEvent>('events', id), [client, id]));
  const [failed, setFailed] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);

  if (!event) return <ListState loading={loading} error={error} empty={t('errors.notFound')} onRetry={reload} />;

  const review = async () => {
    setBusy(true);
    setFailed(null);
    try {
      setData(await client.acknowledgeEvent(event.Id, !event.Acknowledged));
    } catch (err) {
      setFailed(err);
    } finally {
      setBusy(false);
    }
  };

  const name = nameOf(event.CameraId);
  return (
    <ScrollView>
      <Stack.Screen options={{ title: name }} />
      {event.SnapshotUrl ? <Image source={{ uri: client.mediaUrl(event.SnapshotUrl) }} style={styles.snapshot} resizeMode="contain" accessibilityLabel={t('events.snapshotOf', { name })} /> : null}
      <View style={styles.body}>
        <Label size={20} bold accessibilityRole="header">
          {t('enums.eventType.' + event.EventType)}
        </Label>
        <Label tone="muted">{formatDateTime(event.StartUtc, i18n.language)}</Label>
        {event.Summary ? <Label>{event.Summary}</Label> : null}
        {event.Message ? <Label tone="muted">{event.Message}</Label> : null}
        {event.Acknowledged && event.AcknowledgedUtc ? <Label tone="success">{t('events.reviewedBy', { name: event.AcknowledgedBy ?? '', time: formatDateTime(event.AcknowledgedUtc, i18n.language) })}</Label> : null}
        {failed ? (
          <Label tone="danger" accessibilityRole="alert">
            {describeError(t, failed)}
          </Label>
        ) : null}
        {can('Event', 'Update', event.CameraId) ? <Button title={event.Acknowledged ? t('events.unreview') : t('events.review')} onPress={review} disabled={busy} /> : null}
      </View>
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  snapshot: { width: '100%', aspectRatio: 16 / 9, backgroundColor: '#0b0d10' },
  body: { padding: 16, gap: 12 },
});
