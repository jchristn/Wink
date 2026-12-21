import { useCallback, useEffect, useRef, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { nextVideo, playbackCovers, positionToTime, timeToPosition } from '../shared/playback';
import { autoQuality, streamQuality } from '../shared/quality';
import { MAX_RELINKS, retryDelay } from '../shared/recovery';
import { openStream } from '../utils/stream';

/**
 * Plays recorded video by time of day. The server makes a playlist for an hour or so at a time. This loads the playlist a
 * moment needs, skips gaps, and goes on to the next playlist by itself.
 *
 * `spans` are the stretches with video on the day shown. `refreshSpans` loads them again and resolves to the new ones.
 * `onEnd(time)` runs when no more video follows on that day. `quality` is auto, high, or low; a change loads the same moment
 * in the new quality, and Auto switches by itself when the connection is slow and again when it is better.
 *
 * States: idle, loading, ready, none (no video there), failed (see `error`).
 */
export function useFootagePlayer({ cameraId, spans, refreshSpans, onEnd, quality = 'auto' }) {
  const { apiClient } = useAuth();
  const choice = useRef(quality);
  choice.current = quality;
  // Load the same moment again in the quality that is wanted now. Set below, once seek exists.
  const requality = useRef(() => {});
  const video = useRef(null);
  const stream = useRef(null);
  const relinkTimer = useRef(null);
  const playback = useRef(null);
  const request = useRef(0);
  const wanted = useRef(false);
  // Failures since the player last played while the network was up, which count towards telling the person; and all tries,
  // which set the wait before the next one. A network that is down only waits, however long.
  const failures = useRef(0);
  const tries = useRef(0);
  const pending = useRef(null);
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
  // Quality of the playlist that plays, as the server answered.
  const [playingQuality, setPlayingQuality] = useState(null);
  const rateRef = useRef(1);

  // Try again after a wait that grows with each try, or at once when the network comes back.
  const later = useCallback((action) => {
    clearTimeout(relinkTimer.current);
    pending.current = action;
    relinkTimer.current = setTimeout(() => {
      pending.current = null;
      action();
    }, retryDelay(tries.current));
    tries.current += 1;
  }, []);

  const release = useCallback(() => {
    clearTimeout(relinkTimer.current);
    pending.current = null;
    if (stream.current) stream.current.destroy();
    stream.current = null;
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
        const next = await apiClient.startPlayback(cameraId, new Date(target), null, undefined, streamQuality(choice.current));
        if (!current()) return;
        const position = timeToPosition(next.Spans, target);
        if (position === null) {
          setState('none');
          return;
        }
        if (!current() || !video.current) return;
        release();
        settled.current = false;
        playback.current = next;
        setPlayingQuality(next.Quality || 'high');
        const element = video.current;
        const url = apiClient.mediaUrl(next);
        // Playing failed for good (the connection dropped too long, the link expired, a file was deleted): ask for a new
        // playlist from where it stood, a few times with growing waits, before the person is told.
        const fail = () => {
          if (!current()) return;
          const at = positionToTime(next.Spans, (stream.current ? stream.current.position() : 0) || position) || new Date(target);
          // A player that was playing goes on playing after the new link.
          if (!element.paused) wanted.current = true;
          const offline = typeof navigator !== 'undefined' && navigator.onLine === false;
          if (!offline && failures.current >= MAX_RELINKS) {
            release();
            setState('failed');
            return;
          }
          if (!offline) failures.current += 1;
          setState('loading');
          later(() => current() && load(at.getTime(), mine));
        };
        // Auto drops to low when video keeps waiting for data.
        const onWait = (ms) => {
          if (current() && choice.current === 'auto' && autoQuality.stall(ms, Date.now())) requality.current();
        };
        const opened = await openStream(element, url, { startPosition: position, onFatal: fail, onWait });
        if (!current()) {
          opened.destroy();
          return;
        }
        stream.current = opened;
        start();
      } catch (err) {
        if (!current()) return;
        // No answer from the server, as while a phone changes networks: try again before saying so.
        if (err && err.network) {
          later(() => current() && load(target, mine));
          return;
        }
        if (err && err.status === 404) setState('none');
        else {
          setError(err);
          setState('failed');
        }
      }
    },
    [apiClient, cameraId, later, release, start]
  );

  /** Go to a moment, or to the next video after it. With `play`, also start playing. `fresh` loads a new playlist. */
  const seek = useCallback(
    (moment, { play = wanted.current, spans: known = latest.current.spans, fresh = false } = {}) => {
      request.current += 1;
      failures.current = 0;
      tries.current = 0;
      clearTimeout(relinkTimer.current);
      pending.current = null;
      wanted.current = play;
      const target = nextVideo(known || [], moment);
      if (!target) {
        if (video.current) video.current.pause();
        setTime(Number(moment));
        setState('none');
        return false;
      }
      setTime(target.getTime());
      if (!fresh && playback.current && video.current && playbackCovers(playback.current.Spans, target)) {
        const position = timeToPosition(playback.current.Spans, target);
        if (stream.current) stream.current.seek(position);
        else video.current.currentTime = position;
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

  // Another quality: the same moment, in a new playlist. Nothing to do when the range has no such quality.
  useEffect(() => {
    requality.current = () => {
      const now = playback.current;
      const element = video.current;
      if (!now || !element) return;
      const wantedQuality = streamQuality(choice.current);
      if ((now.Quality || 'high') === wantedQuality) return;
      if (wantedQuality === 'low' && !(now.Qualities || []).some((q) => q.Name === 'low')) return;
      const at = positionToTime(now.Spans, stream.current ? stream.current.position() : element.currentTime);
      if (at) seek(at.getTime(), { play: wanted.current || !element.paused, fresh: true });
    };
  }, [seek]);

  useEffect(() => {
    requality.current();
  }, [quality]);

  // Auto goes back to high after a while without trouble.
  useEffect(() => {
    const timer = setInterval(() => {
      if (choice.current === 'auto' && playback.current && playback.current.Quality === 'low' && autoQuality.recover(Date.now())) requality.current();
    }, 15000);
    return () => clearInterval(timer);
  }, []);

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
        if (playback.current && stream.current && settled.current && !element.seeking) setTime(positionToTime(playback.current.Spans, stream.current.position()).getTime());
      },
      loadedmetadata: () => {
        // Safari on iPhone loads no picture until Play is tapped, so a paused player is as ready as it gets.
        if (element.paused && !wanted.current) setState('ready');
      },
      loadeddata: () => {
        settled.current = true;
        setState('ready');
      },
      playing: () => {
        settled.current = true;
        failures.current = 0;
        tries.current = 0;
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

  // The network is back: try now instead of waiting.
  useEffect(() => {
    const onOnline = () => {
      const action = pending.current;
      if (!action) return;
      clearTimeout(relinkTimer.current);
      pending.current = null;
      action();
    };
    window.addEventListener('online', onOnline);
    return () => window.removeEventListener('online', onOnline);
  }, []);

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

  return { video, state, error, time, playing, waiting, rate, seek, toggle, setRate, playingQuality };
}

export default useFootagePlayer;
