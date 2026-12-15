import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView, type VideoPlayer } from 'expo-video';
import { useCallback, useEffect, useRef, useState } from 'react';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { eventRange, timeToPosition, videoPending, VIDEO_RETRY_MS } from '@dashboard/shared/playback';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { Button } from '@/components/ui';
import { useQuery } from '@/data/useQuery';
import { VideoMessage } from './VideoFrame';

/** Move a player to a position and play from there. */
function playFrom(player: VideoPlayer, seconds: number) {
  player.currentTime = seconds;
  player.play();
}

function Player({ url, position, label, onRetry }: { url: string; position: number; label: string; onRetry: () => void }) {
  const { t } = useTranslation();
  const player = useVideoPlayer({ uri: url, contentType: 'hls' }, (p) => {
    p.muted = true;
    p.play();
  });
  const { status } = useEvent(player, 'statusChange', { status: player.status });
  // The playlist starts at a whole file, a little before the event: go to the event once it can play.
  const placed = useRef(false);
  useEventListener(player, 'statusChange', ({ status: next }) => {
    if (next !== 'readyToPlay' || placed.current) return;
    placed.current = true;
    playFrom(player, position);
  });
  if (status === 'error') {
    return (
      <VideoMessage icon="alert-circle-outline" text={t('mobile.video.failed')}>
        <Button label={t('common.retry')} onPress={onRetry} />
      </VideoMessage>
    );
  }
  return (
    <>
      <VideoView player={player} style={StyleSheet.absoluteFill} contentFit="contain" nativeControls accessibilityLabel={label} />
      {status === 'loading' ? <VideoMessage busy text={t('common.loading')} /> : null}
    </>
  );
}

/**
 * Plays the recorded video of an event, from a little before it to a little after. It starts as soon as there is video of
 * the event, and goes on while the rest is being recorded.
 */
export function EventVideo({ event, label }: { event: CameraEvent; label: string }) {
  const { t } = useTranslation();
  const client = useClient();
  // Kept from the first render: an event that ends while its video plays must not start the video again.
  const [range] = useState(() => eventRange(event));
  const { data, error, reload, refresh } = useQuery(useCallback(() => client.followPlayback(event.CameraId, range.from, range.to), [client, event.CameraId, range]));
  const missing = error !== null && (error as { status?: number }).status === 404;
  // Once the video can be played, later changes of the event do not take it away.
  const [playable, setPlayable] = useState(false);
  const saving = !playable && (missing || data !== null) && videoPending(event, missing ? null : data);
  if (data && !saving && !playable) setPlayable(true);
  useEffect(() => {
    if (!saving) return undefined;
    // Quietly, so the message stays on screen between tries.
    const timer = setInterval(() => void refresh(), VIDEO_RETRY_MS);
    return () => clearInterval(timer);
  }, [saving, refresh]);
  if (saving) return <VideoMessage busy text={t('events.videoSaving')} />;
  if (error) {
    return <VideoMessage icon="alert-circle-outline" text={t(missing ? 'events.noVideo' : 'mobile.video.failed')}>{missing ? null : <Button label={t('common.retry')} onPress={() => void reload()} />}</VideoMessage>;
  }
  if (!data) return <VideoMessage busy text={t('common.loading')} />;
  const position = timeToPosition(data.Spans, range.from);
  if (position === null) return <VideoMessage icon="alert-circle-outline" text={t('events.noVideo')} />;
  return <Player key={data.Url} url={client.mediaUrl(data)} position={position} label={label} onRetry={() => void reload()} />;
}
