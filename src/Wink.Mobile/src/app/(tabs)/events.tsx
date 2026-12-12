import { router, useFocusEffect } from 'expo-router';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { FlatList, Image, Pressable, RefreshControl, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { Chip, Label, ListState, Status } from '@/components/ui';
import { useCameras } from '@/data/CamerasContext';
import { usePagedList } from '@/data/usePagedList';
import { formatDateTime } from '@/i18n/format';
import { useColors } from '@/theme';

/** Motion and connection events, newest first. */
export default function EventsScreen() {
  const { t, i18n } = useTranslation();
  const c = useColors();
  const client = useClient();
  const { nameOf } = useCameras();
  const [unreviewed, setUnreviewed] = useState(false);
  const query = useMemo(() => (unreviewed ? { acknowledged: false } : {}), [unreviewed]);
  const { items, error, loading, reload, loadMore } = usePagedList<CameraEvent>('events', query);

  // Coming back from an event shows its new review state. The first focus is covered by the initial load.
  const latest = useRef(reload);
  useEffect(() => {
    latest.current = reload;
  });
  const first = useRef(true);
  useFocusEffect(
    useCallback(() => {
      if (first.current) first.current = false;
      else latest.current();
    }, [])
  );

  return (
    <FlatList
      data={items}
      keyExtractor={(x) => x.Id}
      contentContainerStyle={styles.list}
      onEndReached={loadMore}
      refreshControl={<RefreshControl refreshing={loading && items.length > 0} onRefresh={reload} />}
      ListHeaderComponent={
        <View style={styles.filters}>
          <Chip title={t('enums.operation.All')} selected={!unreviewed} onPress={() => setUnreviewed(false)} />
          <Chip title={t('home.kpi.unreviewed')} selected={unreviewed} onPress={() => setUnreviewed(true)} />
        </View>
      }
      ListEmptyComponent={<ListState loading={loading} error={error} empty={t('home.noEvents')} onRetry={reload} />}
      renderItem={({ item }) => (
        <Pressable accessibilityRole="button" onPress={() => router.push({ pathname: '/event/[id]', params: { id: item.Id } })} style={[styles.row, { backgroundColor: c.surface, borderColor: c.border }]}>
          {item.SnapshotUrl ? <Image source={{ uri: client.mediaUrl(item.SnapshotUrl) }} style={styles.thumb} accessible={false} /> : null}
          <View style={styles.text}>
            <Label bold={!item.Acknowledged}>{nameOf(item.CameraId)}</Label>
            <Status tone={item.EventType === 'CameraOffline' ? 'danger' : item.EventType === 'Motion' ? 'warning' : 'success'} label={t('enums.eventType.' + item.EventType)} />
            <Label size={14} tone="muted">
              {formatDateTime(item.StartUtc, i18n.language)}
            </Label>
          </View>
        </Pressable>
      )}
    />
  );
}

const styles = StyleSheet.create({
  list: { padding: 16, gap: 12 },
  filters: { flexDirection: 'row', gap: 8 },
  row: { flexDirection: 'row', alignItems: 'center', gap: 12, padding: 12, borderWidth: 1, borderRadius: 10 },
  thumb: { width: 112, height: 63, borderRadius: 6 },
  text: { flex: 1, gap: 2 },
});
