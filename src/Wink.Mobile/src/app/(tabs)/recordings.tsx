import { router } from 'expo-router';
import { FlatList, Pressable, RefreshControl, ScrollView, StyleSheet, View } from 'react-native';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { Recording } from '@dashboard/shared/types';
import { Chip, Label, ListState, Status } from '@/components/ui';
import { useCameras } from '@/data/CamerasContext';
import { usePagedList } from '@/data/usePagedList';
import { formatDateTime, formatLength } from '@/i18n/format';
import { useColors } from '@/theme';

/** Recorded video, newest first, for every camera or one. */
export default function RecordingsScreen() {
  const { t, i18n } = useTranslation();
  const c = useColors();
  const { cameras, nameOf } = useCameras();
  const [cameraId, setCameraId] = useState<string | null>(null);
  const query = useMemo(() => ({ cameraId }), [cameraId]);
  const { items, error, loading, reload, loadMore } = usePagedList<Recording>('recordings', query);

  return (
    <FlatList
      data={items}
      keyExtractor={(x) => x.Id}
      contentContainerStyle={styles.list}
      onEndReached={loadMore}
      refreshControl={<RefreshControl refreshing={loading && items.length > 0} onRefresh={reload} />}
      ListHeaderComponent={
        cameras.length > 1 ? (
          <ScrollView horizontal showsHorizontalScrollIndicator={false} contentContainerStyle={styles.filters}>
            <Chip title={t('enums.operation.All')} selected={!cameraId} onPress={() => setCameraId(null)} />
            {cameras.map((x) => (
              <Chip key={x.Id} title={x.Name} selected={cameraId === x.Id} onPress={() => setCameraId(x.Id)} />
            ))}
          </ScrollView>
        ) : null
      }
      ListEmptyComponent={<ListState loading={loading} error={error} empty={t('table.empty')} onRetry={reload} />}
      renderItem={({ item }) => (
        <Pressable
          accessibilityRole="button"
          accessibilityHint={t('recordings.play')}
          onPress={() => router.push({ pathname: '/recording/[id]', params: { id: item.Id, cameraId: item.CameraId, start: item.StartUtc } })}
          style={[styles.row, { backgroundColor: c.surface, borderColor: c.border }]}
        >
          <View style={styles.text}>
            <Label bold>{nameOf(item.CameraId)}</Label>
            <Label size={14} tone="muted">
              {formatDateTime(item.StartUtc, i18n.language)}
            </Label>
          </View>
          {item.HasMotion ? <Status tone="warning" label={t('enums.eventType.Motion')} /> : null}
          <Label size={14}>{formatLength(item.DurationMs)}</Label>
        </Pressable>
      )}
    />
  );
}

const styles = StyleSheet.create({
  list: { padding: 16, gap: 12 },
  filters: { gap: 8 },
  row: { flexDirection: 'row', alignItems: 'center', gap: 12, minHeight: 64, padding: 14, borderWidth: 1, borderRadius: 10 },
  text: { flex: 1, gap: 2 },
});
