import { router, useFocusEffect } from 'expo-router';
import { useCallback, useState } from 'react';
import { FlatList, Pressable, RefreshControl, StyleSheet, View, type ViewToken } from 'react-native';
import { useTranslation } from 'react-i18next';
import { SafeAreaView } from 'react-native-safe-area-context';
import type { Camera, DiscoveryStatus } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { AlertsHint } from '@/components/app/AlertsHint';
import { AppVersion } from '@/components/app/AppVersion';
import { CameraBadge } from '@/components/app/badges';
import { CameraSheet, cameraModel } from '@/components/app/CameraSheet';
import { DefaultPasswordBanner } from '@/components/app/DefaultPasswordBanner';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { LiveWall } from '@/components/app/LiveWall';
import { NetworkSheet } from '@/components/app/NetworkSheet';
import { AppText, Banner, Button, EmptyState, ErrorState, ListRow, LoadingState, Section } from '@/components/ui';
import { LiveVideo } from '@/components/video/LiveVideo';
import { VideoFrame, VideoMessage } from '@/components/video/VideoFrame';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { useAction } from '@/data/useAction';
import { useQuery } from '@/data/useQuery';
import { formatDateTime } from '@/i18n/format';
import { useLayout } from '@/navigation/useLayout';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/typography';

/** Most videos that play at once. Phones have few hardware decoders, and the home's upload is shared. */
const MAX_PLAYING = 6;
const TILE_MIN_WIDTH = 340;
const VIEWABILITY = { itemVisiblePercentThreshold: 30, minimumViewTime: 250 };

/** Cameras that were found and wait for a name or a password. */
export function needsSetup(camera: Camera): boolean {
  return camera.Active && (camera.IsNew || camera.Status === 'NeedsSignIn');
}

/** The wall of cameras: what each one sees now, with the ones that still need setting up on top. */
export function LiveScreen() {
  const { t } = useTranslation();
  const { colors } = useTheme();
  const { contentWidth } = useLayout();
  const { cameras, error, loading, overview, reload } = useHome();
  const [setup, setSetup] = useState<Camera | null>(null);
  const [wallOpen, setWallOpen] = useState(false);
  const [visible, setVisible] = useState<string[]>([]);
  const [focused, setFocused] = useState(true);
  useFocusEffect(
    useCallback(() => {
      setFocused(true);
      return () => setFocused(false);
    }, [])
  );
  const onViewable = useCallback(({ viewableItems }: { viewableItems: ViewToken<Camera>[] }) => setVisible(viewableItems.map((v) => v.item.Id).slice(0, MAX_PLAYING)), []);

  const waiting = cameras.filter(needsSetup);
  const wall = cameras.filter((c) => c.Active && c.Status !== 'NeedsSignIn');
  const columns = Math.max(1, Math.min(3, Math.floor(contentWidth / TILE_MIN_WIDTH)));

  const header = (
    <View>
      <DefaultPasswordBanner />
      <AlertsHint />
      {error && cameras.length ? <ErrorBanner error={error} onRetry={() => void reload()} /> : null}
      {waiting.length ? (
        <Section title={t('mobile.live.found')} footer={t('mobile.live.foundHelp')}>
          {waiting.map((camera) => (
            <ListRow
              key={camera.Id}
              testID="camera-new"
              icon="add-circle-outline"
              title={camera.Name}
              subtitle={[cameraModel(camera), camera.Hostname].filter((x, i, all) => x && all.indexOf(x) === i && x !== camera.Name).join(', ')}
              accessory={<CameraBadge status={camera.Status} />}
              accessibilityValue={t('mobile.cameraStatus.' + camera.Status)}
              accessibilityHint={t('mobile.setup.title')}
              onPress={() => setSetup(camera)}
            />
          ))}
        </Section>
      ) : null}
      {wall.length ? (
        <View style={styles.heading}>
          <AppText variant="subheading" muted accessibilityRole="header" style={styles.summary}>
            {overview ? t('mobile.live.online', { online: wall.filter((c) => c.Status === 'Online').length, total: wall.length }) : ''}
          </AppText>
          <Button testID="live-full-screen" label={t('live.fullScreen')} icon="expand-outline" variant="ghost" onPress={() => setWallOpen(true)} />
        </View>
      ) : null}
    </View>
  );

  const empty = error ? (
    <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={() => void reload()} />
  ) : loading && !cameras.length ? (
    <LoadingState label={t('common.loading')} />
  ) : waiting.length ? null : (
    <EmptyState icon="videocam-outline" title={t('mobile.live.none')} message={t('mobile.live.noneHelp')} />
  );

  return (
    <SafeAreaView edges={['left', 'right']} style={[styles.fill, { backgroundColor: colors.background }]} testID="live">
      <FlatList
        key={columns}
        numColumns={columns}
        data={wall}
        extraData={[visible, focused, wallOpen]}
        keyExtractor={(c) => c.Id}
        contentContainerStyle={styles.list}
        columnWrapperStyle={columns > 1 ? styles.columns : undefined}
        refreshControl={<RefreshControl refreshing={loading && cameras.length > 0} onRefresh={reload} tintColor={colors.primary} />}
        ListHeaderComponent={header}
        ListEmptyComponent={empty}
        ListFooterComponent={
          <>
            {loading && !cameras.length ? null : <Search />}
            <AppVersion />
          </>
        }
        onViewableItemsChanged={onViewable}
        viewabilityConfig={VIEWABILITY}
        renderItem={({ item }) => <Tile camera={item} width={columns > 1 ? `${100 / columns}%` : '100%'} playing={focused && !wallOpen && visible.includes(item.Id)} />}
      />
      {wallOpen && focused ? <LiveWall cameras={wall} onExit={() => setWallOpen(false)} /> : null}
      {setup ? <CameraSheet camera={setup} mode="signIn" onClose={() => setSetup(null)} /> : null}
    </SafeAreaView>
  );
}

function Tile({ camera, width, playing }: { camera: Camera; width: `${number}%`; playing: boolean }) {
  const { t, i18n } = useTranslation();
  const { colors } = useTheme();
  const online = camera.Status === 'Online';
  return (
    <View style={[styles.cell, { width }]}>
      <Pressable
        testID="camera-card"
        accessibilityRole="button"
        accessibilityLabel={[camera.Name, camera.Location, t('mobile.cameraStatus.' + camera.Status)].filter(Boolean).join(', ')}
        accessibilityHint={t('live.open', { name: camera.Name })}
        onPress={() => router.push({ pathname: '/camera/[id]', params: { id: camera.Id } })}
        style={({ pressed }) => [styles.tile, { backgroundColor: colors.surface, borderColor: colors.border, opacity: pressed ? 0.85 : 1 }]}
      >
        <View pointerEvents="none">
          <VideoFrame>
            {!online ? (
              <VideoMessage icon="videocam-off-outline" text={camera.LastSeenUtc && camera.Status === 'Offline' ? t('mobile.camera.offlineSince', { time: formatDateTime(camera.LastSeenUtc, i18n.language) }) : t('mobile.cameraStatus.' + camera.Status)} />
            ) : playing ? (
              <LiveVideo cameraId={camera.Id} quality="low" label={t('live.videoOf', { name: camera.Name })} />
            ) : (
              <VideoMessage icon="videocam-outline" />
            )}
          </VideoFrame>
        </View>
        <View style={styles.bar}>
          <View style={styles.fill}>
            <AppText variant="label" numberOfLines={2}>
              {camera.Name}
            </AppText>
            {camera.Location ? (
              <AppText variant="caption" muted numberOfLines={1}>
                {camera.Location}
              </AppText>
            ) : null}
          </View>
          <CameraBadge status={camera.Status} />
        </View>
      </Pressable>
    </View>
  );
}

/** The search for cameras: when it last ran, a button to run it, and a question when the server needs the network. */
function Search() {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { refresh } = useHome();
  const discovery = useQuery(useCallback(() => client.getDiscovery(), [client]));
  const { busy, error, run, clear } = useAction();
  const [asking, setAsking] = useState(false);
  const status = discovery.data;
  const done = (next: DiscoveryStatus) => {
    discovery.setData(next);
    void refresh();
  };
  return (
    <View style={styles.search}>
      <ErrorBanner error={error} onDismiss={clear} />
      {status?.NeedsNetwork ? <Banner tone="warning" title={t('mobile.network.needed')} message={t('mobile.network.help')} actionLabel={t('mobile.network.title')} onAction={() => setAsking(true)} /> : null}
      <Button testID="search-cameras" label={t(busy ? 'mobile.live.searching' : 'mobile.live.search')} icon="search-outline" variant="ghost" busy={busy} onPress={() => void run(async () => done(await client.runDiscovery()))} />
      {status?.LastRunUtc ? (
        <AppText variant="caption" muted style={styles.center}>
          {t('mobile.live.searched', { time: formatDateTime(status.LastRunUtc, i18n.language) })}
        </AppText>
      ) : null}
      <NetworkSheet open={asking} onClose={() => setAsking(false)} onSaved={done} />
    </View>
  );
}

const styles = StyleSheet.create({
  fill: { flex: 1 },
  list: { flexGrow: 1, paddingVertical: spacing.lg },
  columns: { paddingHorizontal: spacing.xs },
  cell: { paddingHorizontal: spacing.md, paddingBottom: spacing.lg },
  tile: { borderWidth: StyleSheet.hairlineWidth, borderRadius: radius.md, overflow: 'hidden' },
  bar: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', gap: spacing.sm, padding: spacing.md },
  heading: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between', paddingHorizontal: spacing.lg, marginBottom: spacing.sm },
  summary: { flexShrink: 1, textTransform: 'uppercase' },
  search: { paddingVertical: spacing.sm },
  center: { textAlign: 'center' },
});
