import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
import { useCallback, useEffect, useRef, useState } from 'react';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { retryDelay } from '@dashboard/shared/recovery';
import type { MediaLink } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { useLatest } from '@/data/useLatest';
import { useKeepPlaying, type GiveUpReason } from './useKeepPlaying';
import { VideoMessage } from './VideoFrame';

/**
 * Plays an HLS link of live video, muted. `onFail` runs once when the stream cannot go on by itself: it failed, it stood
 * still, or the app came back after a while. `onPlaying` runs when video moves.
 */
export function LivePlayer({ url, label, controls, onFail, onPlaying }: { url: string; label: string; controls: boolean; onFail: (reason: GiveUpReason) => void; onPlaying?: () => void }) {
  const player = useVideoPlayer({ uri: url, contentType: 'hls' }, (p) => {
    p.muted = true;
    p.play();
  });
  const { status } = useEvent(player, 'statusChange', { status: player.status });
  const failed = useRef(false);
  useKeepPlaying(player, {
    live: true,
    onGiveUp: (reason) => {
      if (failed.current) return;
      failed.current = true;
      onFail(reason);
    }
  });
  useEventListener(player, 'playingChange', ({ isPlaying }) => {
    if (isPlaying && onPlaying) onPlaying();
  });
  return (
    <>
      <VideoView player={player} style={StyleSheet.absoluteFill} contentFit="contain" nativeControls={controls} accessibilityLabel={label} />
      {status === 'loading' || status === 'idle' ? <VideoMessage busy /> : null}
    </>
  );
}

/**
 * Live video of a camera. When the stream cannot go on, or the link cannot be had, it asks for a new link after a wait that
 * grows with each failure in a row, and at once when the app comes back after a while. It never gives up.
 */
export function LiveVideo({ cameraId, quality, label, controls = false }: { cameraId: string; quality: 'low' | 'high'; label: string; controls?: boolean }) {
  const { t } = useTranslation();
  // A renewed session gives a new client; the stream that plays must not start over for that.
  const current = useClient();
  const client = useLatest(current);
  const [link, setLink] = useState<MediaLink | null>(null);
  const [lost, setLost] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const failures = useRef(0);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);

  const later = useCallback((now: boolean) => {
    if (timer.current) clearTimeout(timer.current);
    const wait = now ? 0 : retryDelay(failures.current);
    failures.current += 1;
    timer.current = setTimeout(() => setAttempt((a) => a + 1), wait);
  }, []);

  useEffect(() => {
    let live = true;
    client.current
      .startLive(cameraId, quality)
      .then((next) => {
        if (!live) return;
        setLink(next);
      })
      .catch(() => {
        if (!live) return;
        setLost(true);
        later(false);
      });
    return () => {
      live = false;
    };
  }, [cameraId, quality, attempt, client, later]);

  useEffect(
    () => () => {
      if (timer.current) clearTimeout(timer.current);
    },
    []
  );

  const onFail = useCallback(
    (reason: GiveUpReason) => {
      setLink(null);
      setLost(true);
      later(reason === 'resume');
    },
    [later]
  );
  const onPlaying = useCallback(() => {
    failures.current = 0;
    setLost(false);
  }, []);

  if (!link) return <VideoMessage busy text={t(lost ? 'live.lost' : 'live.connecting')} />;
  return <LivePlayer key={link.Url} url={current.mediaUrl(link)} label={label} controls={controls} onFail={onFail} onPlaying={onPlaying} />;
}
