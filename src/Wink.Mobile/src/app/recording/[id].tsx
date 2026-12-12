import { Stack, useLocalSearchParams } from 'expo-router';
import { useCallback } from 'react';
import { ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useClient } from '@/auth/AuthContext';
import { Label } from '@/components/ui';
import { Video } from '@/components/Video';
import { useCameras } from '@/data/CamerasContext';
import { formatDateTime } from '@/i18n/format';

/** Plays one recording. */
export default function RecordingScreen() {
  const { id, cameraId, start } = useLocalSearchParams<{ id: string; cameraId?: string; start?: string }>();
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { nameOf } = useCameras();
  const link = useCallback(() => client.linkRecording(id), [client, id]);
  const title = cameraId ? nameOf(cameraId) : t('enums.resourceType.Recording');
  return (
    <ScrollView>
      <Stack.Screen options={{ title }} />
      <Video link={link} label={title} />
      <View style={styles.body}>{start ? <Label tone="muted">{formatDateTime(start, i18n.language)}</Label> : null}</View>
    </ScrollView>
  );
}

const styles = StyleSheet.create({ body: { padding: 16 } });
