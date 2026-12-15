import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView, type VideoPlayer } from 'expo-video';
import { useCallback, useEffect, useRef } from 'react';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { timeToPosition, videoPending, VIDEO_RETRY_MS } from '@dashboard/shared/playback';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { Button } from '@/components/ui';
import { useQuery } from '@/data/useQuery';
import { VideoMessage } from './VideoFrame';

/** The video starts this long before the event and runs this long after it; an event still going shows a minute. */
const LEAD_MS = 5000;
const TAIL_MS = 5000;
const ONGOING_MS = 60000;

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

/** Plays the recorded video of an event, from a little before it to a little after. */
export function EventVideo({ event, label }: { event: CameraEvent; label: string }) {
  const { t } = useTranslation();
  const client = useClient();
  const start = new Date(event.StartUtc).getTime() - LEAD_MS;
  const end = event.EndUtc ? new Date(event.EndUtc).getTime() + TAIL_MS : new Date(event.StartUtc).getTime() + ONGOING_MS;
  const { data, error, reload, refresh } = useQuery(useCallback(() => client.startPlayback(event.CameraId, new Date(start), new Date(Math.max(end, start + 10000))), [client, event.CameraId, start, end]));
  const missing = error !== null && (error as { status?: number }).status === 404;
  // An alert opened at once comes before the video file is finished: wait for it instead of saying there is none.
  const saving = (missing || data !== null) && videoPending(event, missing ? null : (data?.Spans ?? null));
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
  const position = timeToPosition(data.Spans, start);
  if (position === null) return <VideoMessage icon="alert-circle-outline" text={t('events.noVideo')} />;
  return <Player key={data.Url} url={client.mediaUrl(data)} position={position} label={label} onRetry={() => void reload()} />;
}
