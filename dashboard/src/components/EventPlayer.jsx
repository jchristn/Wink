import { useEffect, useRef, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { eventRange, positionToTime, timeToPosition, videoPending, VIDEO_RETRY_MS } from '../shared/playback';
import { autoQuality, streamQuality } from '../shared/quality';
import { MAX_RELINKS, retryDelay } from '../shared/recovery';
import QualityPicker, { useVideoQuality } from './QualityPicker';
import { openStream } from '../utils/stream';
import Icon from './Icon';
import { LoadingState } from './States';

/** The recorded video of an event, from a little before it to a little after, also while it is still being recorded, with the event's picture until it plays. The picture stays when there is no video. */
function EventPlayer({ event, label, pictureLabel }) {
  const { t } = useLocale();
  const { apiClient } = useAuth();
  // A renewed session gives a new client; the video that plays must not start over for that.
  const client = useRef(apiClient);
  client.current = apiClient;
  const video = useRef(null);
  const [quality, setQuality] = useVideoQuality();
  const choice = useRef(quality);
  choice.current = quality;
  // The playlist that plays, to switch quality from where it stands.
  const shown = useRef(null);
  const [playingQuality, setPlayingQuality] = useState(null);
  const [state, setState] = useState('loading');
  // Bumped to ask again while the video is still being saved, or after playing failed.
  const [attempt, setAttempt] = useState(0);
  // Where to go on after a failure, as a time of day, and how many failures in a row.
  const resume = useRef(null);
  const failures = useRef(0);
  const tries = useRef(0);
  // An event that ends while its video plays must not start the video again.
  const latest = useRef(event);
  latest.current = event;
  const poster = event.SnapshotUrl ? apiClient.mediaUrl(event.SnapshotUrl) : undefined;

  useEffect(() => {
    resume.current = null;
    failures.current = 0;
    tries.current = 0;
  }, [event.Id]);

  useEffect(() => {
    let live = true;
    let stream = null;
    let retry = null;
    const element = video.current;
    const { from, to } = eventRange(latest.current);
    if (attempt === 0) setState('loading');
    // The network is back: ask now instead of waiting.
    const onOnline = () => {
      if (!retry) return;
      clearTimeout(retry);
      retry = null;
      setAttempt((n) => n + 1);
    };
    window.addEventListener('online', onOnline);
    const onPlaying = () => {
      if (!live) return;
      failures.current = 0;
      tries.current = 0;
      setState('ready');
    };
    const onReady = () => live && setState('ready');
    if (element) {
      element.addEventListener('playing', onPlaying);
      element.addEventListener('canplay', onReady);
    }
    (async () => {
      try {
        let playback = null;
        try {
          playback = await client.current.followPlayback(latest.current.CameraId, from, to, undefined, streamQuality(choice.current));
        } catch (err) {
          if (!err || err.status !== 404) throw err;
        }
        if (!live) return;
        // An alert opened at once can come before the first video: wait for it instead of saying there is none.
        if (videoPending(latest.current, playback)) {
          setState('saving');
          retry = setTimeout(() => live && setAttempt((n) => n + 1), VIDEO_RETRY_MS);
          return;
        }
        if (!playback) {
          setState('none');
          return;
        }
        const position = timeToPosition(playback.Spans, resume.current || from) ?? timeToPosition(playback.Spans, from);
        if (position === null || !element) {
          setState('none');
          return;
        }
        // Playing failed (the connection dropped, the link expired): ask for a new playlist and go on from there.
        const onFatal = () => {
          if (!live) return;
          const at = positionToTime(playback.Spans, (stream ? stream.position() : 0) || position);
          if (at) resume.current = at;
          // Only failures while the network is up count towards telling the person.
          const offline = navigator.onLine === false;
          if (!offline && failures.current >= MAX_RELINKS) {
            setState('failed');
            return;
          }
          setState('loading');
          retry = setTimeout(() => live && setAttempt((n) => n + 1), retryDelay(tries.current));
          tries.current += 1;
          if (!offline) failures.current += 1;
        };
        setState((now) => (now === 'saving' ? 'loading' : now));
        shown.current = { playback, element };
        setPlayingQuality(playback.Quality || 'high');
        // Auto drops to low when video keeps waiting for data.
        const onWait = (ms) => {
          if (live && choice.current === 'auto' && autoQuality.stall(ms, Date.now())) requalityRef.current();
        };
        stream = await openStream(element, client.current.mediaUrl(playback), { startPosition: position, onFatal, onWait });
        if (!live) {
          stream.destroy();
          return;
        }
        shown.current = { playback, element, stream };
        element.play().catch(() => {});
      } catch (err) {
        if (!live) return;
        // No answer, as while a phone changes networks: wait and ask again, however long it takes.
        if (err && err.network) {
          setState('loading');
          retry = setTimeout(() => live && setAttempt((n) => n + 1), retryDelay(tries.current));
          tries.current += 1;
          return;
        }
        setState(err && err.status === 404 ? 'none' : 'failed');
      }
    })();
    return () => {
      live = false;
      window.removeEventListener('online', onOnline);
      if (retry) clearTimeout(retry);
      if (element) {
        element.removeEventListener('playing', onPlaying);
        element.removeEventListener('canplay', onReady);
      }
      if (stream) stream.destroy();
    };
  }, [event.Id, event.CameraId, event.StartUtc, attempt]);

  // Another quality: ask again from where the video stands. Nothing to do when the range has no such quality.
  const requality = () => {
    const now = shown.current;
    if (!now) return;
    const wanted = streamQuality(choice.current);
    if ((now.playback.Quality || 'high') === wanted) return;
    if (wanted === 'low' && !(now.playback.Qualities || []).some((q) => q.Name === 'low')) return;
    const at = positionToTime(now.playback.Spans, now.stream ? now.stream.position() : now.element.currentTime);
    if (at) resume.current = at;
    shown.current = null;
    setAttempt((n) => n + 1);
  };
  const requalityRef = useRef(requality);
  requalityRef.current = requality;

  useEffect(() => {
    requalityRef.current();
  }, [quality]);

  // Auto goes back to high after a while without trouble.
  useEffect(() => {
    const timer = setInterval(() => {
      const now = shown.current;
      if (choice.current === 'auto' && now && now.playback.Quality === 'low' && autoQuality.recover(Date.now())) requalityRef.current();
    }, 15000);
    return () => clearInterval(timer);
  }, []);

  const again = () => {
    failures.current = 0;
    setState('loading');
    setAttempt((n) => n + 1);
  };

  if (state === 'none' || state === 'failed') {
    return (
      <div className="event-player">
        {poster ? <img className="event-snapshot" src={poster} alt={pictureLabel} /> : null}
        <p className="event-player-note muted" role="status">
          <Icon name="alert" size={14} />
          {state === 'none' ? t('events.noVideo') : t('footage.playFailed')}
        </p>
        {state === 'failed' ? (
          <button type="button" className="button button-secondary button-sm" onClick={again}>
            {t('common.retry')}
          </button>
        ) : null}
      </div>
    );
  }
  return (
    <div className="event-player">
      <div className="video-frame">
        <video ref={video} poster={poster} controls muted playsInline aria-label={label} />
        {state === 'loading' ? (
          <div className="video-overlay is-light">
            <LoadingState compact />
          </div>
        ) : null}
        {state === 'saving' ? (
          <div className="video-overlay is-light">
            <LoadingState compact label={t('events.videoSaving')} />
          </div>
        ) : null}
      </div>
      <div className="event-player-quality">
        <QualityPicker value={quality} onChange={setQuality} playing={playingQuality} />
      </div>
    </div>
  );
}

export default EventPlayer;
