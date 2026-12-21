import { useEvent, useEventListener } from 'expo';
import { useVideoPlayer, VideoView, type VideoPlayer } from 'expo-video';
import { useCallback, useEffect, useRef, useState } from 'react';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { eventRange, positionToTime, timeToPosition, videoPending, VIDEO_RETRY_MS } from '@dashboard/shared/playback';
import { ApiError } from '@dashboard/shared/client';
import { autoQuality, streamQuality, type StreamQuality } from '@dashboard/shared/quality';
import { MAX_RELINKS, retryDelay } from '@dashboard/shared/recovery';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { Button } from '@/components/ui';
import { latest, useLatest } from '@/data/useLatest';
import { useQuery } from '@/data/useQuery';
import { useVideoQuality } from '@/data/videoQuality';
import { useKeepPlaying } from './useKeepPlaying';
import { VideoMessage } from './VideoFrame';

/** Move a player to a position and play from there. */
function playFrom(player: VideoPlayer, seconds: number) {
  player.currentTime = seconds;
  player.play();
}

function Player({ url, position, label, onFail, onPlaying, onWait, onTime }: { url: string; position: number; label: string; onFail: (seconds: number) => void; onPlaying: () => void; onWait: (ms: number) => void; onTime: (seconds: number) => void }) {
  const { t } = useTranslation();
  const player = useVideoPlayer({ uri: url, contentType: 'hls' }, (p) => {
    p.muted = true;
    p.timeUpdateEventInterval = 1;
    p.play();
  });
  useEventListener(player, 'timeUpdate', ({ currentTime }) => onTime(currentTime));
  const { status } = useEvent(player, 'statusChange', { status: player.status });
  // The playlist starts at a whole file, a little before the event: go to the event once it can play.
  const placed = useRef(false);
  const failed = useRef(false);
  useEventListener(player, 'statusChange', ({ status: next }) => {
    if (next !== 'readyToPlay' || placed.current) return;
    placed.current = true;
    playFrom(player, position);
  });
  useEventListener(player, 'playingChange', ({ isPlaying }) => {
    if (isPlaying) onPlaying();
  });
  useKeepPlaying(player, {
    live: false,
    onWait,
    onGiveUp: () => {
      if (failed.current) return;
      failed.current = true;
      let at = position;
      try {
        at = player.currentTime || position;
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

/**
 * Plays the recorded video of an event, from a little before it to a little after. It starts as soon as there is video of
 * the event, and goes on while the rest is being recorded.
 */
export function EventVideo({ event, label, onQuality }: { event: CameraEvent; label: string; onQuality?: (quality: StreamQuality) => void }) {
  const { t } = useTranslation();
  const current = useClient();
  // A renewed session gives a new client; the video that plays must not start over for that.
  const client = useLatest(current);
  // Kept from the first render: an event that ends while its video plays must not start the video again.
  const [range] = useState(() => eventRange(event));
  // The quality picked, and the stream asked for: Auto changes that by itself.
  const [quality] = useVideoQuality();
  const [asked, setAsked] = useState<StreamQuality>(() => streamQuality(quality));
  const seconds = useRef(0);
  const { data, error, reload, refresh } = useQuery(useCallback(() => latest(client).followPlayback(event.CameraId, range.from, range.to, undefined, asked), [client, event.CameraId, range, asked]));
  const [resumeFrom, setResumeFrom] = useState<number | null>(null);
  // Another quality goes on from where the video is.
  const switchTo = useCallback(
    (next: StreamQuality) => {
      if (next === asked) return;
      if (data) {
        const at = positionToTime(data.Spans, seconds.current);
        if (at) setResumeFrom(at.getTime());
        if (next === 'low' && !(data.Qualities ?? []).some((q) => q.Name === 'low')) return;
      }
      setAsked(next);
    },
    [asked, data]
  );
  // A new pick. The first run only asks for what is already asked.
  const switchRef = useLatest(switchTo);
  useEffect(() => {
    switchRef.current(streamQuality(quality));
  }, [quality, switchRef]);
  const told = useLatest(onQuality);
  useEffect(() => {
    if (data) told.current?.(data.Quality ?? 'high');
  }, [data, told]);
  useEffect(() => {
    if (quality !== 'auto' || asked !== 'low') return undefined;
    const timer = setInterval(() => {
      if (autoQuality.recover(Date.now())) switchTo('high');
    }, 15000);
    return () => clearInterval(timer);
  }, [quality, asked, switchTo]);
  const onWait = useCallback(
    (ms: number) => {
      if (quality === 'auto' && asked === 'high' && autoQuality.stall(ms, Date.now())) switchTo('low');
    },
    [quality, asked, switchTo]
  );
  const onTime = useCallback((at: number) => {
    seconds.current = at;
  }, []);
  const missing = error !== null && (error as { status?: number }).status === 404;
  // Once the video can be played, later changes of the event do not take it away.
  const [playable, setPlayable] = useState(false);
  // After a failure: where to go on, as a time of day, how many failures in a row, and whether to stop trying.
  const [resumeAt, setResumeAt] = useState<number | null>(null);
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
  const saving = !playable && (missing || data !== null) && videoPending(event, missing ? null : data);
  if (data && !saving && !playable) setPlayable(true);
  useEffect(() => {
    if (!saving) return undefined;
    // Quietly, so the message stays on screen between tries.
    const timer = setInterval(() => void refresh(), VIDEO_RETRY_MS);
    return () => clearInterval(timer);
  }, [saving, refresh]);

  const onFail = useCallback(
    (seconds: number) => {
      const at = data ? positionToTime(data.Spans, seconds) : null;
      if (at) setResumeAt(at.getTime());
      if (failures.current >= MAX_RELINKS) {
        setFailed(true);
        return;
      }
      if (timer.current) clearTimeout(timer.current);
      timer.current = setTimeout(() => void reload(), retryDelay(failures.current));
      failures.current += 1;
    },
    [data, reload]
  );
  const onPlaying = useCallback(() => {
    failures.current = 0;
  }, []);
  const retry = useCallback(() => {
    failures.current = 0;
    setFailed(false);
    void reload();
  }, [reload]);

  if (saving) return <VideoMessage busy text={t('events.videoSaving')} />;
  if (offline && !failed) return <VideoMessage busy text={t('common.loading')} />;
  if (failed || (error && !missing)) {
    return (
      <VideoMessage icon="alert-circle-outline" text={t('mobile.video.failed')}>
        <Button label={t('common.retry')} onPress={retry} />
      </VideoMessage>
    );
  }
  if (missing) return <VideoMessage icon="alert-circle-outline" text={t('events.noVideo')} />;
  if (!data) return <VideoMessage busy text={t('common.loading')} />;
  const from = resumeAt ?? resumeFrom;
  const position = (from !== null ? timeToPosition(data.Spans, from) : null) ?? timeToPosition(data.Spans, range.from);
  if (position === null) return <VideoMessage icon="alert-circle-outline" text={t('events.noVideo')} />;
  return <Player key={data.Url} url={current.mediaUrl(data)} position={position} label={label} onFail={onFail} onPlaying={onPlaying} onWait={onWait} onTime={onTime} />;
}
