import { router } from 'expo-router';
import { FlatList, Pressable, RefreshControl, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { CameraStatus } from '@dashboard/shared/types';
import { Label, ListState, Status } from '@/components/ui';
import { useCameras } from '@/data/CamerasContext';
import { useColors } from '@/theme';

const TONES: Record<CameraStatus, 'success' | 'danger' | 'warning' | 'muted'> = { Online: 'success', Offline: 'danger', Unknown: 'warning', Disabled: 'muted' };

/** Cameras and whether they are online. Tapping one shows it live. */
export default function CamerasScreen() {
  const { t } = useTranslation();
  const c = useColors();
  const { cameras, error, loading, reload } = useCameras();
  return (
    <FlatList
      data={cameras}
      keyExtractor={(x) => x.Id}
      contentContainerStyle={styles.list}
      refreshControl={<RefreshControl refreshing={loading && cameras.length > 0} onRefresh={reload} />}
      ListEmptyComponent={<ListState loading={loading} error={error} empty={t('live.none')} onRetry={reload} />}
      renderItem={({ item }) => (
        <Pressable testID="camera-card" accessibilityRole="button" accessibilityLabel={t('live.open', { name: item.Name })} onPress={() => router.push({ pathname: '/camera/[id]', params: { id: item.Id } })} style={[styles.row, { backgroundColor: c.surface, borderColor: c.border }]}>
          <View style={styles.text}>
            <Label bold>{item.Name}</Label>
            {item.Location ? (
              <Label size={14} tone="muted">
                {item.Location}
              </Label>
            ) : null}
          </View>
          <Status tone={TONES[item.Status]} label={t('enums.cameraStatus.' + item.Status)} />
        </Pressable>
      )}
    />
  );
}

const styles = StyleSheet.create({
  list: { padding: 16, gap: 12 },
  row: { flexDirection: 'row', alignItems: 'center', gap: 12, minHeight: 64, padding: 16, borderWidth: 1, borderRadius: 10 },
  text: { flex: 1, gap: 2 },
});
