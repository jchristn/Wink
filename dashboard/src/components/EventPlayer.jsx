import { useEffect, useRef, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { eventRange, timeToPosition, videoPending, VIDEO_RETRY_MS } from '../shared/playback';
import Icon from './Icon';
import { LoadingState } from './States';

/** The recorded video of an event, from a little before it to a little after, also while it is still being recorded, with the event's picture until it plays. The picture stays when there is no video. */
function EventPlayer({ event, label, pictureLabel }) {
  const { t } = useLocale();
  const { apiClient } = useAuth();
  const video = useRef(null);
  const [state, setState] = useState('loading');
  // Bumped to ask again while the video is still being saved.
  const [attempt, setAttempt] = useState(0);
  // An event that ends while its video plays must not start the video again.
  const latest = useRef(event);
  latest.current = event;
  const poster = event.SnapshotUrl ? apiClient.mediaUrl(event.SnapshotUrl) : undefined;

  useEffect(() => {
    let live = true;
    let hls = null;
    let retry = null;
    const element = video.current;
    const { from, to } = eventRange(latest.current);
    if (attempt === 0) setState('loading');
    (async () => {
      try {
        let playback = null;
        try {
          playback = await apiClient.followPlayback(latest.current.CameraId, from, to);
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
        const position = timeToPosition(playback.Spans, from);
        if (position === null || !element) {
          setState('none');
          return;
        }
        if (position === null || !element) {
          setState('none');
          return;
        }
        const url = apiClient.mediaUrl(playback);
        const { default: Hls } = await import('hls.js');
        if (!live) return;
        if (Hls.isSupported()) {
          hls = new Hls({ startPosition: position, maxBufferLength: 30 });
          hls.on(Hls.Events.ERROR, (_, data) => data.fatal && live && setState('failed'));
          hls.loadSource(url);
          hls.attachMedia(element);
        } else {
          element.addEventListener('loadedmetadata', () => (element.currentTime = position), { once: true });
          element.addEventListener('error', () => live && setState('failed'), { once: true });
          element.src = url;
        }
        setState('ready');
        element.play().catch(() => {});
      } catch (err) {
        if (live) setState(err && err.status === 404 ? 'none' : 'failed');
      }
    })();
    return () => {
      live = false;
      if (retry) clearTimeout(retry);
      if (hls) hls.destroy();
      if (element) {
        element.pause();
        element.removeAttribute('src');
      }
    };
  }, [apiClient, event.Id, event.CameraId, event.StartUtc, attempt]);

  if (state === 'none' || state === 'failed') {
    return (
      <div className="event-player">
        {poster ? <img className="event-snapshot" src={poster} alt={pictureLabel} /> : null}
        <p className="event-player-note muted" role="status">
          <Icon name="alert" size={14} />
          {state === 'none' ? t('events.noVideo') : t('footage.playFailed')}
        </p>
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
    </div>
  );
}

export default EventPlayer;
