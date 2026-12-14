import { useEvent } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
import { useCallback, useEffect } from 'react';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useClient } from '@/auth/AuthContext';
import { useQuery } from '@/data/useQuery';
import { VideoMessage } from './VideoFrame';

const RETRY_MS = 5000;

/** Plays an HLS link of live video, muted. `onFail` runs a moment after the stream fails. */
export function LivePlayer({ url, label, controls, onFail }: { url: string; label: string; controls: boolean; onFail: () => void }) {
  const { t } = useTranslation();
  const player = useVideoPlayer({ uri: url, contentType: 'hls' }, (p) => {
    p.muted = true;
    p.play();
  });
  const { status } = useEvent(player, 'statusChange', { status: player.status });
  useEffect(() => {
    if (status !== 'error') return undefined;
    const timer = setTimeout(onFail, RETRY_MS);
    return () => clearTimeout(timer);
  }, [status, onFail]);
  return (
    <>
      <VideoView player={player} style={StyleSheet.absoluteFill} contentFit="contain" nativeControls={controls} accessibilityLabel={label} />
      {status === 'error' ? <VideoMessage busy text={t('live.lost')} /> : status === 'loading' ? <VideoMessage busy /> : null}
    </>
  );
}

/** Live video of a camera. When the stream fails, or its link expires, it asks for a new link after a moment. */
export function LiveVideo({ cameraId, quality, label, controls = false }: { cameraId: string; quality: 'low' | 'high'; label: string; controls?: boolean }) {
  const { t } = useTranslation();
  const client = useClient();
  const { data, error, refresh, reload } = useQuery(useCallback(() => client.startLive(cameraId, quality), [client, cameraId, quality]));
  useEffect(() => {
    if (!error) return undefined;
    const timer = setTimeout(refresh, RETRY_MS);
    return () => clearTimeout(timer);
  }, [error, refresh]);
  if (error) return <VideoMessage busy text={t('live.lost')} />;
  if (!data) return <VideoMessage busy text={t('live.connecting')} />;
  return <LivePlayer key={data.Url} url={client.mediaUrl(data)} label={label} controls={controls} onFail={() => void reload()} />;
}
