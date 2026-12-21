import { router, Stack, useFocusEffect } from 'expo-router';
import { useCallback, useMemo, useState } from 'react';
import { Linking, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { StreamQuality } from '@dashboard/shared/quality';
import type { CameraEvent } from '@dashboard/shared/types';
import { CameraBadge } from '@/components/app/badges';
import { CameraDeviceSection } from '@/components/app/CameraDeviceSection';
import { CameraSheet, type CameraSheetMode } from '@/components/app/CameraSheet';
import { EventRow } from '@/components/app/EventRow';
import { AppText, Banner, Button, EmptyState, ErrorState, KeyValueRow, ListRow, LoadingState, Screen, Section } from '@/components/ui';
import { LiveVideo } from '@/components/video/LiveVideo';
import { QualityControl } from '@/components/video/QualityControl';
import { VideoFrame, VideoMessage } from '@/components/video/VideoFrame';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { usePagedList } from '@/data/usePagedList';
import { useVideoQuality } from '@/data/videoQuality';
import { formatDateTime } from '@/i18n/format';
import { openFootage } from '@/navigation/openFootage';
import { spacing, useLargeText } from '@/theme/typography';

/** One camera: live video, its recordings and events, and what it is. */
export function CameraScreen({ id }: { id: string }) {
  const { t, i18n } = useTranslation();
  const large = useLargeText();
  const { cameras, loading, error, reload, refresh } = useHome();
  const camera = cameras.find((c) => c.Id === id);
  const [sheet, setSheet] = useState<CameraSheetMode | null>(null);
  const [focused, setFocused] = useState(true);
  const [quality, setQuality] = useVideoQuality();
  const [playingQuality, setPlayingQuality] = useState<StreamQuality | null>(null);
  useFocusEffect(
    useCallback(() => {
      setFocused(true);
      return () => setFocused(false);
    }, [])
  );
  const { items: events, refresh: refreshEvents } = usePagedList<CameraEvent>('events', useMemo(() => ({ cameraId: id }), [id]));
  useAutoRefresh('camera', () => {
    void refresh();
    void refreshEvents();
  });

  if (!camera) {
    return (
      <Screen>
        <Stack.Screen options={{ title: t('cameras.camera') }} />
        {loading ? <LoadingState label={t('common.loading')} /> : error ? <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={() => void reload()} /> : <EmptyState icon="videocam-off-outline" title={t('errors.notFound')} />}
      </Screen>
    );
  }

  const signIn = camera.Status === 'NeedsSignIn';
  const label = t('live.videoOf', { name: camera.Name });
  return (
    <Screen testID="camera" maxWidth={960}>
      <Stack.Screen options={{ title: camera.Name }} />
      <View style={styles.video}>
        <VideoFrame>
          {camera.Status !== 'Online' ? (
            <VideoMessage icon={signIn ? 'key-outline' : 'videocam-off-outline'} text={t('mobile.cameraStatus.' + camera.Status)} />
          ) : focused ? (
            <LiveVideo cameraId={camera.Id} quality={quality} label={label} controls onQuality={setPlayingQuality} />
          ) : null}
        </VideoFrame>
      </View>
      {camera.Status === 'Online' ? <QualityControl value={quality} onChange={setQuality} playing={playingQuality} /> : null}
      <View style={[styles.head, large ? styles.headStacked : null]}>
        <View style={large ? null : styles.fill}>
          <AppText variant="heading" accessibilityRole="header">
            {camera.Name}
          </AppText>
          {camera.Location ? <AppText muted>{camera.Location}</AppText> : null}
        </View>
        <CameraBadge status={camera.Status} />
      </View>
      {signIn || camera.IsNew ? (
        <Banner tone="info" title={t(signIn ? 'mobile.camera.needsSignIn' : 'mobile.camera.isNew')} message={t('mobile.camera.setupHelp')} actionLabel={t('mobile.setup.title')} onAction={() => setSheet('signIn')} />
      ) : null}
      {camera.Status === 'Offline' ? <Banner tone="danger" title={t('mobile.camera.offline')} message={camera.StatusMessage ?? t('mobile.camera.offlineHelp')} /> : null}
      {camera.DetectedHostname ? <Banner tone="warning" title={t('mobile.camera.moved')} message={t('mobile.camera.movedHelp', { address: camera.DetectedHostname })} /> : null}
      {signIn ? null : (
        <View style={styles.actions}>
          <Button testID="see-footage" label={t('mobile.camera.footage')} icon="time-outline" onPress={() => openFootage(camera.Id)} />
        </View>
      )}
      {events.length ? (
        <Section title={t('home.recentEvents')}>
          {events.slice(0, 5).map((event) => (
            <EventRow key={event.Id} event={event} onPress={() => router.navigate({ pathname: '/event/[id]', params: { id: event.Id } })} />
          ))}
        </Section>
      ) : null}
      <Section title={t('mobile.camera.about')}>
        <KeyValueRow label={t('cameras.model')} value={[camera.Manufacturer, camera.Model].filter(Boolean).join(' ')} />
        <KeyValueRow label={t('cameras.address')} value={camera.Hostname} mono />
        {camera.WebUrl ? <KeyValueRow testID="camera-web-page" label={t('cameras.device.webPage')} value={camera.WebUrl} mono onPress={() => void Linking.openURL(camera.WebUrl!).catch(() => undefined)} /> : null}
        <KeyValueRow label={t('mobile.camera.firmware')} value={camera.FirmwareVersion} />
        <KeyValueRow label={t('cameras.recording')} value={t('enums.recordingMode.' + camera.RecordingMode)} />
        <KeyValueRow label={t('cameras.lastSeen')} value={camera.LastSeenUtc ? formatDateTime(camera.LastSeenUtc, i18n.language) : t('common.never')} />
        <ListRow testID="camera-settings-open" icon="options-outline" title={t('cameras.settings')} subtitle={t('mobile.cameraSettings.summary')} onPress={() => router.navigate({ pathname: '/camera-settings/[id]', params: { id: camera.Id } })} />
        <ListRow testID="camera-edit" icon="create-outline" title={t('mobile.camera.edit')} onPress={() => setSheet('rename')} />
        <ListRow testID="camera-sign-in" icon="key-outline" title={t('mobile.camera.signInAgain')} onPress={() => setSheet('signIn')} />
      </Section>
      {signIn || camera.IsNew ? null : <CameraDeviceSection camera={camera} />}
      <CameraSheet camera={camera} mode={sheet} onClose={() => setSheet(null)} />
    </Screen>
  );
}

const styles = StyleSheet.create({
  fill: { flex: 1, minWidth: 180 },
  video: { marginTop: -spacing.lg },
  head: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', gap: spacing.md, padding: spacing.lg },
  headStacked: { flexDirection: 'column', alignItems: 'flex-start', gap: spacing.sm },
  actions: { paddingHorizontal: spacing.lg, marginBottom: spacing.lg },
});
