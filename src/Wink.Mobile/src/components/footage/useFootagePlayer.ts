import { useEventListener } from 'expo';
import { useFocusEffect } from 'expo-router';
import { useVideoPlayer, type VideoPlayer } from 'expo-video';
import { useCallback, useEffect, useRef, useState } from 'react';
import { AppState } from 'react-native';
import { ApiError } from '@dashboard/shared/client';
import { dayKey } from '@dashboard/shared/localDay';
import { nextVideo, playbackCovers, positionToTime, timeToPosition } from '@dashboard/shared/playback';
import { autoQuality, streamQuality, type StreamQuality, type VideoQuality } from '@dashboard/shared/quality';
import { MAX_RELINKS, retryDelay } from '@dashboard/shared/recovery';
import type { Playback, TimeRange } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { useKeepPlaying } from '@/components/video/useKeepPlaying';
import { useLatest } from '@/data/useLatest';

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
 * one when it ends, so the person sees one continuous recording. `quality` is auto, high, or low: a change loads the same
 * moment in the new quality, and Auto switches by itself while the connection is slow and again when it is better.
 */
export function useFootagePlayer(cameraId: string | null, spans: TimeRange[], quality: VideoQuality = 'auto') {
  // A renewed session gives a new client; the video that plays must not start over for that.
  const client = useLatest(useClient());
  const player = useVideoPlayer(null, (p) => {
    p.muted = true;
    p.timeUpdateEventInterval = 0.5;
  });
  const [time, setTime] = useState(() => Date.now());
  const [state, setState] = useState<FootageState>('loading');
  const [playing, setPlaying] = useState(false);
  const [muted, setMuted] = useState(true);
  const [playingQuality, setPlayingQuality] = useState<StreamQuality | null>(null);
  const choice = useLatest(quality);
  const loaded = useRef<Playback | null>(null);
  const run = useRef(0);
  const wanted = useRef<{ position: number; until: number; play: boolean } | null>(null);
  // New links asked for since the player last moved, and the pending wait before the next one.
  const failures = useRef(0);
  const tries = useRef(0);
  const relink = useRef<ReturnType<typeof setTimeout> | null>(null);
  // True while the person wants video to play, so a player that stands still then is stuck.
  const wantPlay = useRef(false);
  const spansRef = useRef(spans);
  useEffect(() => {
    spansRef.current = spans;
  }, [spans]);

  const start = useCallback(
    (position: number, play: boolean) => {
      wanted.current = { position, until: Date.now() + SEEK_MS, play };
      wantPlay.current = play;
      seek(player, position);
      if (play) player.play();
      else player.pause();
    },
    [player]
  );

  // The latest goTo, for the timer that tries again.
  const again = useRef<((when: number, play: boolean, fresh: boolean, retry: boolean) => Promise<void>) | null>(null);

  /** Go to a moment. Where nothing was recorded, the next video plays. `retry` keeps the count of failures in a row. */
  const goTo = useCallback(
    async (when: number, play = true, fresh = false, retry = false) => {
      if (!cameraId) return;
      const mine = ++run.current;
      if (relink.current) clearTimeout(relink.current);
      if (!retry) {
        failures.current = 0;
        tries.current = 0;
      }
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
      wantPlay.current = false;
      player.pause();
      setState('loading');
      try {
        const next = await client.current.startPlayback(cameraId, new Date(target), null, undefined, streamQuality(choice.current));
        if (mine !== run.current) return;
        const at = timeToPosition(next.Spans, target);
        if (at === null) return setState('none');
        // Known before the new source loads, so that its first events (ready, or an error) are not missed.
        loaded.current = next;
        setPlayingQuality(next.Quality ?? 'high');
        await player.replaceAsync({ uri: client.current.mediaUrl(next), contentType: 'hls' });
        if (mine !== run.current) return;
        start(at, play);
      } catch (err) {
        if (mine !== run.current) return;
        if (err instanceof ApiError && err.status === 404) return setState('none');
        // No answer, as while the phone changes networks or has none: wait and ask again, however long it takes.
        if (err instanceof ApiError && err.network) {
          relink.current = setTimeout(() => void again.current?.(target, play, true, true), retryDelay(tries.current));
          tries.current += 1;
          return;
        }
        setState('error');
      }
    },
    [cameraId, client, player, start, choice]
  );
  useEffect(() => {
    again.current = goTo;
  }, [goTo]);

  /** The player cannot go on (the link expired, the network was gone too long): ask for a new link from where it stood. */
  const recover = useCallback(() => {
    if (!loaded.current) return;
    const at = positionToTime(loaded.current.Spans, player.currentTime)?.getTime() ?? time;
    if (failures.current >= MAX_RELINKS) {
      wantPlay.current = false;
      return setState('error');
    }
    const play = wanted.current?.play ?? wantPlay.current;
    loaded.current = null;
    setState('loading');
    if (relink.current) clearTimeout(relink.current);
    relink.current = setTimeout(() => void goTo(at, play, true, true), retryDelay(tries.current));
    tries.current += 1;
    failures.current += 1;
  }, [player, time, goTo]);

  /** Load the same moment in the quality that is wanted now. Nothing to do when the range has no such quality. */
  const requality = useCallback(() => {
    const now = loaded.current;
    if (!now) return;
    const want = streamQuality(choice.current);
    if ((now.Quality ?? 'high') === want) return;
    if (want === 'low' && !(now.Qualities ?? []).some((q) => q.Name === 'low')) return;
    const at = positionToTime(now.Spans, player.currentTime)?.getTime();
    if (at !== undefined) void goTo(at, wantPlay.current || player.playing, true);
  }, [player, goTo, choice]);

  // A new pick. The latest pick is known by then, because its effect runs first.
  const requalityRef = useLatest(requality);
  useEffect(() => {
    requalityRef.current();
  }, [quality, requalityRef]);

  // Auto goes back to high after a while without trouble.
  useEffect(() => {
    const timer = setInterval(() => {
      if (choice.current === 'auto' && loaded.current?.Quality === 'low' && autoQuality.recover(Date.now())) requality();
    }, 15000);
    return () => clearInterval(timer);
  }, [choice, requality]);

  useKeepPlaying(player, {
    live: false,
    // Right after a seek the player loads; that is not a stall.
    wanting: () => wantPlay.current && loaded.current !== null && !(wanted.current && Date.now() < wanted.current.until),
    onGiveUp: () => recover(),
    onWait: (ms) => {
      if (choice.current === 'auto' && autoQuality.stall(ms, Date.now())) requality();
    }
  });

  useEventListener(player, 'playingChange', ({ isPlaying }) => setPlaying(isPlaying));
  useEventListener(player, 'statusChange', ({ status }) => {
    if (!loaded.current) return;
    if (status === 'readyToPlay') {
      // Some devices ignore a seek that comes before the playlist has loaded.
      const w = wanted.current;
      if (w && Math.abs(player.currentTime - w.position) > 2) seek(player, w.position);
      setState('ready');
    }
  });
  useEventListener(player, 'timeUpdate', ({ currentTime }) => {
    const spansNow = loaded.current?.Spans;
    if (!spansNow) return;
    const w = wanted.current;
    if (w && Math.abs(currentTime - w.position) > 2 && Date.now() < w.until) return;
    wanted.current = null;
    if (wantPlay.current) {
      failures.current = 0;
      tries.current = 0;
    }
    const at = positionToTime(spansNow, currentTime);
    if (at) setTime(at.getTime());
  });
  useEventListener(player, 'playToEnd', () => {
    const end = positionToTime(loaded.current?.Spans ?? [], Infinity)?.getTime();
    if (end === undefined) return;
    if (nextVideo(spansRef.current, end + 1000) || end < Date.now() - UNFINISHED_MS) void goTo(end + 1);
    else {
      wantPlay.current = false;
      setState('end');
    }
  });

  // Nothing plays behind another tab.
  useFocusEffect(
    useCallback(
      () => () => {
        wantPlay.current = false;
        try {
          player.pause();
        } catch {
          // Already released.
        }
      },
      [player]
    )
  );

  // The system pauses video when the app goes to the background; that is not a stall.
  useEffect(() => {
    const subscription = AppState.addEventListener('change', (next) => {
      if (next !== 'active') wantPlay.current = false;
    });
    return () => subscription.remove();
  }, []);

  useEffect(
    () => () => {
      if (relink.current) clearTimeout(relink.current);
    },
    []
  );

  const toggle = useCallback(() => {
    if (player.playing) {
      wantPlay.current = false;
      player.pause();
    } else if (state === 'end' || state === 'error' || !loaded.current) void goTo(time);
    else {
      wantPlay.current = true;
      player.play();
    }
  }, [player, state, goTo, time]);

  const toggleMuted = useCallback(() => {
    const next = !muted;
    mute(player, next);
    setMuted(next);
  }, [player, muted]);

  return { player, time, state, playing, muted, goTo, toggle, toggleMuted, playingQuality };
}
