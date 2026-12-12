import { useCallback, useEffect, useRef, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { nextVideo, playbackCovers, positionToTime, timeToPosition } from '../shared/playback';

/**
 * Plays recorded video by time of day. The server makes a playlist for an hour or so at a time. This loads the playlist a
 * moment needs, skips gaps, and goes on to the next playlist by itself.
 *
 * `spans` are the stretches with video on the day shown. `refreshSpans` loads them again and resolves to the new ones.
 * `onEnd(time)` runs when no more video follows on that day.
 *
 * States: idle, loading, ready, none (no video there), failed (see `error`).
 */
export function useFootagePlayer({ cameraId, spans, refreshSpans, onEnd }) {
  const { apiClient } = useAuth();
  const video = useRef(null);
  const hls = useRef(null);
  const playback = useRef(null);
  const request = useRef(0);
  const wanted = useRef(false);
  const retried = useRef(false);
  // False while a new playlist loads, when the position of the player means nothing yet.
  const settled = useRef(false);
  const latest = useRef({});
  latest.current = { spans, refreshSpans, onEnd };

  const [state, setState] = useState('idle');
  const [error, setError] = useState(null);
  const [time, setTime] = useState(null);
  const [playing, setPlaying] = useState(false);
  const [waiting, setWaiting] = useState(false);
  const [rate, setRateState] = useState(1);
  const rateRef = useRef(1);

  const release = useCallback(() => {
    if (hls.current) hls.current.destroy();
    hls.current = null;
    playback.current = null;
    if (video.current && video.current.hasAttribute('src')) {
      video.current.removeAttribute('src');
      video.current.load();
    }
  }, []);

  const start = useCallback(async () => {
    const element = video.current;
    if (!element) return;
    element.playbackRate = rateRef.current;
    if (!wanted.current) return;
    try {
      await element.play();
    } catch (err) {
      // The browser refused to start by itself. The play button still works.
      if (err && err.name === 'NotAllowedError') {
        wanted.current = false;
        setPlaying(false);
      }
    }
  }, []);

  const load = useCallback(
    async (target, mine) => {
      setState('loading');
      setError(null);
      const current = () => mine === request.current;
      try {
        const next = await apiClient.startPlayback(cameraId, new Date(target));
        if (!current()) return;
        const position = timeToPosition(next.Spans, target);
        if (position === null) {
          setState('none');
          return;
        }
        const { default: Hls } = await import('hls.js');
        if (!current() || !video.current) return;
        release();
        settled.current = false;
        playback.current = next;
        const element = video.current;
        const url = apiClient.mediaUrl(next);
        const fail = () => {
          if (!current()) return;
          // A link can expire or a file can be deleted while it plays, so ask for a new playlist once.
          const at = positionToTime(next.Spans, element.currentTime || position);
          playback.current = null;
          if (!retried.current) {
            retried.current = true;
            load(at.getTime(), mine);
          } else setState('failed');
        };
        if (Hls.isSupported()) {
          const player = new Hls({ startPosition: position, maxBufferLength: 30, backBufferLength: 60 });
          hls.current = player;
          player.on(Hls.Events.ERROR, (_, data) => data.fatal && fail());
          player.loadSource(url);
          player.attachMedia(element);
        } else {
          element.addEventListener('loadedmetadata', () => (element.currentTime = position), { once: true });
          element.addEventListener('error', fail, { once: true });
          element.src = url;
        }
        start();
      } catch (err) {
        if (!current()) return;
        if (err && err.status === 404) setState('none');
        else {
          setError(err);
          setState('failed');
        }
      }
    },
    [apiClient, cameraId, release, start]
  );

  /** Go to a moment, or to the next video after it. With `play`, also start playing. */
  const seek = useCallback(
    (moment, { play = wanted.current, spans: known = latest.current.spans } = {}) => {
      request.current += 1;
      retried.current = false;
      wanted.current = play;
      const target = nextVideo(known || [], moment);
      if (!target) {
        if (video.current) video.current.pause();
        setTime(Number(moment));
        setState('none');
        return false;
      }
      setTime(target.getTime());
      if (playback.current && playbackCovers(playback.current.Spans, target)) {
        video.current.currentTime = timeToPosition(playback.current.Spans, target);
        setState('ready');
        setError(null);
        start();
      } else {
        if (video.current) video.current.pause();
        load(target.getTime(), request.current);
      }
      return true;
    },
    [load, start]
  );

  // The playlist ended: go on with the video that follows.
  const advance = useCallback(async () => {
    if (!playback.current) return;
    const mine = request.current;
    const end = positionToTime(playback.current.Spans, Number.MAX_SAFE_INTEGER).getTime();
    const known = await latest.current.refreshSpans().catch(() => latest.current.spans);
    if (mine !== request.current) return;
    if (nextVideo(known || [], end + 500)) seek(end + 500, { play: true, spans: known });
    else {
      setPlaying(false);
      latest.current.onEnd(end);
    }
  }, [seek]);

  useEffect(() => {
    const element = video.current;
    if (!element) return undefined;
    const handlers = {
      timeupdate: () => {
        if (playback.current && settled.current && !element.seeking) setTime(positionToTime(playback.current.Spans, element.currentTime).getTime());
      },
      loadeddata: () => {
        settled.current = true;
        setState('ready');
      },
      playing: () => {
        settled.current = true;
        retried.current = false;
        setState('ready');
        setWaiting(false);
        setPlaying(true);
      },
      canplay: () => setWaiting(false),
      waiting: () => setWaiting(true),
      pause: () => setPlaying(false),
      ended: advance
    };
    for (const [name, handler] of Object.entries(handlers)) element.addEventListener(name, handler);
    return () => {
      for (const [name, handler] of Object.entries(handlers)) element.removeEventListener(name, handler);
    };
  }, [advance]);

  // Another camera starts from nothing.
  useEffect(
    () => () => {
      request.current += 1;
      release();
      setState('idle');
      setError(null);
      setTime(null);
      setPlaying(false);
    },
    [cameraId, release]
  );

  const toggle = () => {
    if (playing) {
      wanted.current = false;
      video.current.pause();
    } else if (state === 'ready' && playback.current) {
      wanted.current = true;
      start();
    } else if (time !== null) seek(time, { play: true });
  };

  const setRate = (value) => {
    rateRef.current = value;
    setRateState(value);
    if (video.current) video.current.playbackRate = value;
  };

  return { video, state, error, time, playing, waiting, rate, seek, toggle, setRate };
}

export default useFootagePlayer;
