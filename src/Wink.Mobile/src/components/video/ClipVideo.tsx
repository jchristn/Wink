import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView, type VideoPlayer } from 'expo-video';
import { useCallback, useEffect, useRef, useState } from 'react';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { ApiError } from '@dashboard/shared/client';
import { MAX_RELINKS, retryDelay } from '@dashboard/shared/recovery';
import { useClient } from '@/auth/AuthContext';
import { Button } from '@/components/ui';
import { latest, useLatest } from '@/data/useLatest';
import { useQuery } from '@/data/useQuery';
import { useKeepPlaying } from './useKeepPlaying';
import { VideoMessage } from './VideoFrame';

/** Move a player to a position. */
function seekTo(player: VideoPlayer, seconds: number) {
  player.currentTime = seconds;
}

function Player({ url, start, label, onFail, onPlaying }: { url: string; start: number; label: string; onFail: (seconds: number) => void; onPlaying: () => void }) {
  const { t } = useTranslation();
  const player = useVideoPlayer({ uri: url, contentType: 'progressive' }, (p) => p.play());
  const { status } = useEvent(player, 'statusChange', { status: player.status });
  const placed = useRef(false);
  const failed = useRef(false);
  // After a failure, go on from where it stopped.
  useEventListener(player, 'statusChange', ({ status: next }) => {
    if (next !== 'readyToPlay' || placed.current) return;
    placed.current = true;
    if (start > 0) seekTo(player, start);
  });
  useEventListener(player, 'playingChange', ({ isPlaying }) => {
    if (isPlaying) onPlaying();
  });
  useKeepPlaying(player, {
    live: false,
    onGiveUp: () => {
      if (failed.current) return;
      failed.current = true;
      let at = start;
      try {
        at = player.currentTime || start;
      } catch {
        // Released.
      }
      onFail(at);
    }
  });
  return (
    <>
      <VideoView player={player} style={StyleSheet.absoluteFill} contentFit="contain" nativeControls accessibilityLabel={label} />
      {status === 'loading' || status === 'error' ? <VideoMessage busy text={t('common.loading')} /> : null}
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

/**
 * Plays a saved clip. When playing fails, for example because the connection dropped or the link expired, it asks for a
 * new link and goes on from where it was, a few times before it says so.
 */
export function ClipVideo({ clipId, label }: { clipId: string; label: string }) {
  const current = useClient();
  // A renewed session gives a new client; the clip that plays must not start over for that.
  const client = useLatest(current);
  const { data, error, reload } = useQuery(useCallback(() => latest(client).linkClip(clipId), [client, clipId]));
  const [resumeAt, setResumeAt] = useState(0);
  const [failed, setFailed] = useState(false);
  const failures = useRef(0);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);
  useEffect(
    () => () => {
      if (timer.current) clearTimeout(timer.current);
    },
    []
  );
  // No answer, as while the phone changes networks or has none: ask again, however long it takes.
  const offline = error instanceof ApiError && error.network;
  const tries = useRef(0);
  useEffect(() => {
    if (!offline) {
      tries.current = 0;
      return undefined;
    }
    const wait = setTimeout(() => void reload(), retryDelay(tries.current));
    tries.current += 1;
    return () => clearTimeout(wait);
  }, [offline, error, reload]);
  const onFail = useCallback(
    (seconds: number) => {
      setResumeAt(seconds);
      if (failures.current >= MAX_RELINKS) {
        setFailed(true);
        return;
      }
      if (timer.current) clearTimeout(timer.current);
      timer.current = setTimeout(() => void reload(), retryDelay(failures.current));
      failures.current += 1;
    },
    [reload]
  );
  const onPlaying = useCallback(() => {
    failures.current = 0;
  }, []);
  const retry = useCallback(() => {
    failures.current = 0;
    setFailed(false);
    void reload();
  }, [reload]);
  if (offline && !failed) return <VideoMessage busy />;
  if (error || failed) return <VideoProblem onRetry={retry} />;
  if (!data) return <VideoMessage busy />;
  return <Player key={data.Url} url={current.mediaUrl(data)} start={resumeAt} label={label} onFail={onFail} onPlaying={onPlaying} />;
}
