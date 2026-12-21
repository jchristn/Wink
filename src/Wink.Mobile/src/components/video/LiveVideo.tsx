import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
import { useCallback, useEffect, useRef, useState } from 'react';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { autoQuality, streamQuality, type StreamQuality, type VideoQuality } from '@dashboard/shared/quality';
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
export function LivePlayer({ url, label, controls, onFail, onPlaying, onWait }: { url: string; label: string; controls: boolean; onFail: (reason: GiveUpReason) => void; onPlaying?: () => void; onWait?: (ms: number) => void }) {
  const player = useVideoPlayer({ uri: url, contentType: 'hls' }, (p) => {
    p.muted = true;
    p.play();
  });
  const { status } = useEvent(player, 'statusChange', { status: player.status });
  const failed = useRef(false);
  useKeepPlaying(player, {
    live: true,
    onWait,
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
 * grows with each failure in a row, and at once when the app comes back after a while. It never gives up. With quality
 * auto it switches to low while video keeps waiting, and back to high after a while; `onQuality` tells which plays.
 */
export function LiveVideo({ cameraId, quality, label, controls = false, onQuality }: { cameraId: string; quality: VideoQuality; label: string; controls?: boolean; onQuality?: (quality: StreamQuality) => void }) {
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

  // The stream asked for. Auto changes it by itself; a new pick sets it again.
  const [asked, setAsked] = useState<StreamQuality>(() => streamQuality(quality));
  const [pick, setPick] = useState(quality);
  if (pick !== quality) {
    setPick(quality);
    setAsked(streamQuality(quality));
  }
  const told = useLatest(onQuality);
  useEffect(() => {
    told.current?.(asked);
  }, [asked, told]);
  useEffect(() => {
    if (quality !== 'auto' || asked !== 'low') return undefined;
    const timer = setInterval(() => {
      if (autoQuality.recover(Date.now())) setAsked('high');
    }, 15000);
    return () => clearInterval(timer);
  }, [quality, asked]);
  const onWait = useCallback(
    (ms: number) => {
      if (quality === 'auto' && asked === 'high' && autoQuality.stall(ms, Date.now())) setAsked('low');
    },
    [quality, asked]
  );

  useEffect(() => {
    let live = true;
    // The stream that plays now goes on until the new link is there.
    client.current
      .startLive(cameraId, asked)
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
  }, [cameraId, asked, attempt, client, later]);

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
  return <LivePlayer key={link.Url} url={current.mediaUrl(link)} label={label} controls={controls} onFail={onFail} onPlaying={onPlaying} onWait={onWait} />;
}
