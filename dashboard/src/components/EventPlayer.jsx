import { useEffect, useRef, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { timeToPosition } from '../shared/playback';
import Icon from './Icon';
import { LoadingState } from './States';

// The video starts a little before the event and runs a little past it; an event still going shows a minute.
const LEAD_MS = 5000;
const TAIL_MS = 5000;
const ONGOING_MS = 60000;

/** The recorded video of an event, with the event's picture until it plays. The picture stays when there is no video. */
function EventPlayer({ event, label, pictureLabel }) {
  const { t } = useLocale();
  const { apiClient } = useAuth();
  const video = useRef(null);
  const [state, setState] = useState('loading');
  const poster = event.SnapshotUrl ? apiClient.mediaUrl(event.SnapshotUrl) : undefined;

  useEffect(() => {
    let live = true;
    let hls = null;
    const element = video.current;
    const start = new Date(event.StartUtc).getTime() - LEAD_MS;
    const end = event.EndUtc ? new Date(event.EndUtc).getTime() + TAIL_MS : new Date(event.StartUtc).getTime() + ONGOING_MS;
    setState('loading');
    (async () => {
      try {
        const playback = await apiClient.startPlayback(event.CameraId, new Date(start), new Date(Math.max(end, start + 10000)));
        const position = timeToPosition(playback.Spans, start);
        if (!live) return;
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
      if (hls) hls.destroy();
      if (element) {
        element.pause();
        element.removeAttribute('src');
      }
    };
  }, [apiClient, event.CameraId, event.StartUtc, event.EndUtc]);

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
      </div>
    </div>
  );
}

export default EventPlayer;
