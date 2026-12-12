import { useEvent } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
import { useCallback } from 'react';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useClient } from '@/auth/AuthContext';
import { Button } from '@/components/ui';
import { useQuery } from '@/data/useQuery';
import { VideoMessage } from './VideoFrame';

function Player({ url, label, onRetry }: { url: string; label: string; onRetry: () => void }) {
  const { t } = useTranslation();
  const player = useVideoPlayer({ uri: url, contentType: 'progressive' }, (p) => p.play());
  const { status } = useEvent(player, 'statusChange', { status: player.status });
  if (status === 'error') return <VideoProblem onRetry={onRetry} />;
  return (
    <>
      <VideoView player={player} style={StyleSheet.absoluteFill} contentFit="contain" nativeControls accessibilityLabel={label} />
      {status === 'loading' ? <VideoMessage busy text={t('common.loading')} /> : null}
    </>
  );
}

function VideoProblem({ onRetry }: { onRetry: () => void }) {
  const { t } = useTranslation();
  return (
    <VideoMessage icon="alert-circle-outline" text={t('mobile.video.failed')}>
      <Button label={t('common.retry')} onPress={onRetry} />
    </VideoMessage>
  );
}

/** Plays a saved clip. */
export function ClipVideo({ clipId, label }: { clipId: string; label: string }) {
  const client = useClient();
  const { data, error, reload } = useQuery(useCallback(() => client.linkClip(clipId), [client, clipId]));
  if (error) return <VideoProblem onRetry={() => void reload()} />;
  if (!data) return <VideoMessage busy />;
  return <Player key={data.Url} url={client.mediaUrl(data)} label={label} onRetry={() => void reload()} />;
}
