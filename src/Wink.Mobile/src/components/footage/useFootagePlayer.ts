import { useEventListener } from 'expo';
import { useFocusEffect } from 'expo-router';
import { useVideoPlayer, type VideoPlayer } from 'expo-video';
import { useCallback, useEffect, useRef, useState } from 'react';
import { ApiError } from '@dashboard/shared/client';
import { dayKey } from '@dashboard/shared/localDay';
import { nextVideo, playbackCovers, positionToTime, timeToPosition } from '@dashboard/shared/playback';
import type { Playback, TimeRange } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';

/** `none`: no video at this time. `end`: the newest video has played. */
export type FootageState = 'loading' | 'ready' | 'none' | 'end' | 'error';

/** How long the player may take to arrive after a seek before its position counts again. */
const SEEK_MS = 4000;
/** Video this recent is still being written, so there is nothing to continue with. */
const UNFINISHED_MS = 90000;

function seek(player: VideoPlayer, seconds: number): void {
  player.currentTime = seconds;
}

function mute(player: VideoPlayer, muted: boolean): void {
  player.muted = muted;
}

/** The moment itself where there is video, otherwise the next moment of the same day that has some. Null when there is none. */
export function videoFrom(spans: TimeRange[], when: number): number | null {
  const next = nextVideo(spans, when)?.getTime() ?? null;
  return next !== null && dayKey(next) === dayKey(when) ? next : null;
}

/**
 * Plays what a camera recorded, from any moment on. The server gives a playlist of an hour or so, and this loads the next
 * one when it ends, so the person sees one continuous recording.
 */
export function useFootagePlayer(cameraId: string | null, spans: TimeRange[]) {
  const client = useClient();
  const player = useVideoPlayer(null, (p) => {
    p.muted = true;
    p.timeUpdateEventInterval = 0.5;
  });
  const [time, setTime] = useState(() => Date.now());
  const [state, setState] = useState<FootageState>('loading');
  const [playing, setPlaying] = useState(false);
  const [muted, setMuted] = useState(true);
  const loaded = useRef<Playback | null>(null);
  const run = useRef(0);
  const wanted = useRef<{ position: number; until: number; play: boolean } | null>(null);
  const recovered = useRef(false);
  const spansRef = useRef(spans);
  useEffect(() => {
    spansRef.current = spans;
  }, [spans]);

  const start = useCallback(
    (position: number, play: boolean) => {
      wanted.current = { position, until: Date.now() + SEEK_MS, play };
      seek(player, position);
      if (play) player.play();
      else player.pause();
    },
    [player]
  );

  /** Go to a moment. Where nothing was recorded, the next video plays. */
  const goTo = useCallback(
    async (when: number, play = true, fresh = false) => {
      if (!cameraId) return;
      const mine = ++run.current;
      const target = videoFrom(spansRef.current, when) ?? when;
      setTime(target);
      const current = fresh ? null : loaded.current;
      const position = current && playbackCovers(current.Spans, target) ? timeToPosition(current.Spans, target) : null;
      if (position !== null) {
        setState('ready');
        start(position, play);
        return;
      }
      loaded.current = null;
      player.pause();
      setState('loading');
      try {
        const next = await client.startPlayback(cameraId, new Date(target));
        if (mine !== run.current) return;
        const at = timeToPosition(next.Spans, target);
        if (at === null) return setState('none');
        await player.replaceAsync({ uri: client.mediaUrl(next), contentType: 'hls' });
        if (mine !== run.current) return;
        loaded.current = next;
        start(at, play);
      } catch (err) {
        if (mine === run.current) setState(err instanceof ApiError && err.status === 404 ? 'none' : 'error');
      }
    },
    [cameraId, client, player, start]
  );

  useEventListener(player, 'playingChange', ({ isPlaying }) => setPlaying(isPlaying));
  useEventListener(player, 'statusChange', ({ status }) => {
    if (!loaded.current) return;
    if (status === 'readyToPlay') {
      // Some devices ignore a seek that comes before the playlist has loaded.
      const w = wanted.current;
      if (w && Math.abs(player.currentTime - w.position) > 2) seek(player, w.position);
      setState('ready');
    } else if (status === 'error') {
      // Links expire. One new link is tried before the person is told.
      if (recovered.current) return setState('error');
      recovered.current = true;
      void goTo(time, wanted.current?.play ?? true, true);
    }
  });
  useEventListener(player, 'timeUpdate', ({ currentTime }) => {
    const spansNow = loaded.current?.Spans;
    if (!spansNow) return;
    const w = wanted.current;
    if (w && Math.abs(currentTime - w.position) > 2 && Date.now() < w.until) return;
    wanted.current = null;
    recovered.current = false;
    const at = positionToTime(spansNow, currentTime);
    if (at) setTime(at.getTime());
  });
  useEventListener(player, 'playToEnd', () => {
    const end = positionToTime(loaded.current?.Spans ?? [], Infinity)?.getTime();
    if (end === undefined) return;
    if (nextVideo(spansRef.current, end + 1000) || end < Date.now() - UNFINISHED_MS) void goTo(end + 1);
    else setState('end');
  });

  // Nothing plays behind another tab.
  useFocusEffect(
    useCallback(
      () => () => {
        try {
          player.pause();
        } catch {
          // Already released.
        }
      },
      [player]
    )
  );

  const toggle = useCallback(() => {
    if (player.playing) player.pause();
    else if (state === 'end' || !loaded.current) void goTo(time);
    else player.play();
  }, [player, state, goTo, time]);

  const toggleMuted = useCallback(() => {
    const next = !muted;
    mute(player, next);
    setMuted(next);
  }, [player, muted]);

  return { player, time, state, playing, muted, goTo, toggle, toggleMuted };
}
