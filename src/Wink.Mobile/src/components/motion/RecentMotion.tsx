import { useCallback, useMemo, useState, type ReactElement } from 'react';
import { ActivityIndicator, FlatList, Image, Pressable, RefreshControl, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { MOTION_RANGES, recentStart, type MotionRangeId } from '@dashboard/shared/motion';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { AppText, Button, EmptyState, ErrorState, Icon, LoadingState, SegmentedControl, SelectField } from '@/components/ui';
import { usePaneWidth } from '@/components/ui/paneWidth';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { usePagedList } from '@/data/usePagedList';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { formatDateTime, formatLength, formatTime, joinIsolated } from '@/i18n/format';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/typography';
import { formatScore } from './motionFormat';

/** What the recent motion list shows: one camera or all, and a range, or the window of a heatmap cell. */
export interface MotionFilter {
  cameraId: string | null;
  range: MotionRangeId;
  window: { fromUtc: string; toUtc: string } | null;
}

const ALL = '__all';

/** Cards side by side when the pane is wide enough for each to be at least this wide. */
export function columnsFor(width: number): number {
  return Math.max(1, Math.min(4, Math.floor(width / 260)));
}

/** One motion event: the picture, the camera, when, how long, and the score. */
function MotionCard({ event, camera, onPress }: { event: CameraEvent; camera: string; onPress: () => void }) {
  const { t, i18n } = useTranslation();
  const { colors } = useTheme();
  const client = useClient();
  const when = formatDateTime(event.StartUtc, i18n.language);
  const length = event.EndUtc ? formatLength(new Date(event.EndUtc).getTime() - new Date(event.StartUtc).getTime()) : t('events.ongoing');
  const score = t('motion.score', { value: formatScore(event.Score, i18n.language) });
  return (
    <Pressable
      testID="motion-card"
      accessibilityRole="button"
      accessibilityLabel={joinIsolated([camera, when, t('events.length') + ' ' + length, score])}
      onPress={onPress}
      style={({ pressed }) => [styles.card, { backgroundColor: pressed ? colors.background : colors.surface, borderColor: colors.border }]}
    >
      <View style={[styles.picture, { backgroundColor: event.SnapshotUrl ? colors.video : colors.background }]}>
        {event.SnapshotUrl ? (
          <Image source={{ uri: client.mediaUrl(event.SnapshotUrl) }} style={StyleSheet.absoluteFill} resizeMode="cover" accessible={false} />
        ) : (
          <View style={styles.none}>
            <Icon name="image-outline" color="textMuted" />
            <AppText variant="caption" muted>
              {t('motion.noPicture')}
            </AppText>
          </View>
        )}
      </View>
      <View style={styles.text}>
        <AppText variant="label" numberOfLines={1}>
          {camera}
        </AppText>
        <AppText variant="caption" muted>
          {when}
        </AppText>
        <AppText variant="caption" muted>
          {joinIsolated([length, score])}
        </AppText>
      </View>
    </Pressable>
  );
}

/** Motion events with their pictures, newest first, for one camera or all, over a range or a heatmap cell. */
export function RecentMotion({ filter, onFilter, onOpen, header }: { filter: MotionFilter; onFilter: (next: MotionFilter) => void; onOpen: (id: string) => void; header: ReactElement }) {
  const { t, i18n } = useTranslation();
  const { colors } = useTheme();
  const { cameras, nameOf } = useHome();
  const width = usePaneWidth();
  const columns = columnsFor(width);
  // The start of a range moves with the clock: it is taken again when the list is pulled or the range changes.
  const [since, setSince] = useState(() => recentStart(filter.range).toISOString());
  const query = useMemo(
    () => ({
      eventType: 'Motion',
      ordering: 'CreatedDescending',
      cameraId: filter.cameraId,
      fromUtc: filter.window ? filter.window.fromUtc : since,
      toUtc: filter.window ? filter.window.toUtc : null,
    }),
    [filter.cameraId, filter.window, since]
  );
  const list = usePagedList<CameraEvent>('events', query);
  useAutoRefresh('events', () => void list.refresh());
  const pull = useCallback(() => {
    if (filter.window) list.reload();
    else setSince(recentStart(filter.range).toISOString());
  }, [filter.window, filter.range, list]);

  const setRange = (range: MotionRangeId) => {
    setSince(recentStart(range).toISOString());
    onFilter({ ...filter, range, window: null });
  };

  const filters = (
    <View style={styles.filters}>
      {header}
      <SelectField
        testID="motion-camera"
        label={t('cameras.camera')}
        closeLabel={t('common.close')}
        value={filter.cameraId ?? ALL}
        options={[{ value: ALL, label: t('cameras.all') }, ...cameras.map((c) => ({ value: c.Id, label: c.Name }))]}
        onChange={(value) => onFilter({ ...filter, cameraId: value === ALL ? null : value })}
      />
      {filter.window ? (
        <View style={[styles.window, { borderColor: colors.border, backgroundColor: colors.surface }]} testID="motion-window">
          <AppText variant="caption">
            {t('motion.between', { from: formatDateTime(filter.window.fromUtc, i18n.language), to: formatTime(filter.window.toUtc, i18n.language, false) })}
          </AppText>
          <Button label={t('motion.showRange')} variant="ghost" icon="close" onPress={() => {
              setSince(recentStart(filter.range).toISOString());
              onFilter({ ...filter, window: null });
            }} testID="motion-window-clear" />
        </View>
      ) : (
        <SegmentedControl
          label={t('chart.range')}
          value={filter.range}
          onChange={setRange}
          options={MOTION_RANGES.map((r) => ({ value: r.id, label: t('chart.ranges.' + r.id), testID: 'motion-range-' + r.id }))}
        />
      )}
    </View>
  );

  const { items, error, loading, loadMore } = list;
  return (
    <FlatList
      key={'columns-' + columns}
      testID="motion-list"
      data={items}
      numColumns={columns}
      keyExtractor={(x) => x.Id}
      columnWrapperStyle={columns > 1 ? styles.gridRow : undefined}
      renderItem={({ item }) => (
        <View style={[styles.cell, { flexBasis: `${100 / columns}%`, maxWidth: `${100 / columns}%` }]}>
          <MotionCard event={item} camera={nameOf(item.CameraId)} onPress={() => onOpen(item.Id)} />
        </View>
      )}
      style={{ backgroundColor: colors.background }}
      contentContainerStyle={styles.content}
      onEndReachedThreshold={0.5}
      onEndReached={loadMore}
      refreshControl={<RefreshControl refreshing={loading && items.length > 0} onRefresh={pull} tintColor={colors.primary} />}
      ListHeaderComponent={filters}
      ListEmptyComponent={
        error ? <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={list.reload} /> : loading ? <LoadingState label={t('common.loading')} /> : <EmptyState icon="walk-outline" title={t('motion.none')} message={t('motion.noneHelp')} />
      }
      ListFooterComponent={
        items.length && loading ? (
          <View style={styles.footer}>
            <ActivityIndicator color={colors.primary} />
          </View>
        ) : null
      }
    />
  );
}

const styles = StyleSheet.create({
  content: { flexGrow: 1, paddingBottom: spacing.xl, paddingHorizontal: spacing.sm },
  filters: { padding: spacing.sm, paddingBottom: 0 },
  window: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', justifyContent: 'space-between', gap: spacing.xs, borderWidth: 1, borderRadius: radius.md, paddingLeft: spacing.md, marginBottom: spacing.lg, marginTop: spacing.sm },
  gridRow: { gap: 0 },
  cell: { flexGrow: 1, padding: spacing.xs },
  card: { borderRadius: radius.md, borderWidth: StyleSheet.hairlineWidth, overflow: 'hidden' },
  picture: { aspectRatio: 16 / 9, alignItems: 'center', justifyContent: 'center' },
  none: { alignItems: 'center', gap: spacing.xs },
  text: { padding: spacing.sm, gap: 2 },
  footer: { padding: spacing.lg },
});
