import { Stack, useLocalSearchParams } from 'expo-router';
import { useCallback } from 'react';
import { ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useClient } from '@/auth/AuthContext';
import { Label } from '@/components/ui';
import { Video } from '@/components/Video';
import { useCameras } from '@/data/CamerasContext';

/** One camera, live. */
export default function CameraScreen() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { t } = useTranslation();
  const client = useClient();
  const { cameras, nameOf } = useCameras();
  const link = useCallback(() => client.startLive(id, 'high'), [client, id]);
  const camera = cameras.find((c) => c.Id === id);
  return (
    <ScrollView>
      <Stack.Screen options={{ title: nameOf(id) }} />
      <Video link={link} live label={t('live.videoOf', { name: nameOf(id) })} />
      <View style={styles.body}>
        {camera?.Location ? <Label tone="muted">{camera.Location}</Label> : null}
        {camera?.Status === 'Offline' && camera.StatusMessage ? <Label tone="danger">{camera.StatusMessage}</Label> : null}
      </View>
    </ScrollView>
  );
}

const styles = StyleSheet.create({ body: { padding: 16, gap: 8 } });
