import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { LoadingState } from './States';
import Icon from './Icon';
import { describeError } from '../utils/errors';
import { openStream } from '../utils/stream';
import { LIVE_RESUME_AFTER_MS, MAX_RELINKS, retryDelay } from '../shared/recovery';
import { autoQuality, streamQuality } from '../shared/quality';

/**
 * Live HLS player. It asks the server for a temporary link and plays it. Small faults are repaired in place; when that
 * cannot help (the link expired, the server stopped the stream, the network was gone) it asks for a new link after a wait
 * that grows with each failure, at once when the network comes back, and when the page is shown again after a while.
 * `quality` is low, high, or auto: Auto switches to low while video keeps waiting, and back to high after a while.
 * `onQuality(quality)` tells which stream plays.
 */
export function LivePlayer({ cameraId, quality = 'low', controls = false, label, onQuality }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  // A renewed session gives a new client; the stream that plays must not start over for that.
  const client = useRef(apiClient);
  client.current = apiClient;
  const translate = useRef(t);
  translate.current = t;
  const video = useRef(null);
  const failures = useRef(0);
  const told = useRef(onQuality);
  told.current = onQuality;
  const [state, setState] = useState('loading');
  const [error, setError] = useState(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let live = true;
    let stream = null;
    let timer = null;
    let hiddenAt = null;
    const element = video.current;
    const asked = streamQuality(quality);
    if (told.current) told.current(asked);

    const again = () => live && setAttempt((a) => a + 1);
    const fail = (message) => {
      if (!live || timer) return;
      setState('error');
      setError(message);
      timer = setTimeout(again, retryDelay(failures.current));
      failures.current += 1;
    };
    const onPlaying = () => {
      if (!live) return;
      failures.current = 0;
      setState('playing');
      setError(null);
    };
    const now = () => {
      clearTimeout(timer);
      timer = null;
      again();
    };
    const onOnline = () => timer && now();
    const onVisibility = () => {
      if (document.hidden) hiddenAt = Date.now();
      else if (hiddenAt !== null && Date.now() - hiddenAt > LIVE_RESUME_AFTER_MS) now();
      if (!document.hidden) hiddenAt = null;
    };
    element.addEventListener('playing', onPlaying);
    window.addEventListener('online', onOnline);
    document.addEventListener('visibilitychange', onVisibility);
    // Auto goes back to high after a while without trouble.
    const recover = setInterval(() => {
      if (quality === 'auto' && asked === 'low' && autoQuality.recover(Date.now())) now();
    }, 15000);

    (async () => {
      try {
        const link = await client.current.startLive(cameraId, asked);
        if (!live) return;
        // Auto drops to low when video keeps waiting for data.
        const onWait = (ms) => {
          if (live && quality === 'auto' && asked === 'high' && autoQuality.stall(ms, Date.now())) now();
        };
        stream = await openStream(element, client.current.mediaUrl(link), { live: true, onFatal: () => fail(null), onWait });
        if (!live) {
          stream.destroy();
          return;
        }
        element.play().catch(() => {});
      } catch (err) {
        fail(describeError(translate.current, err));
      }
    })();

    return () => {
      live = false;
      clearTimeout(timer);
      clearInterval(recover);
      element.removeEventListener('playing', onPlaying);
      window.removeEventListener('online', onOnline);
      document.removeEventListener('visibilitychange', onVisibility);
      if (stream) stream.destroy();
    };
  }, [cameraId, quality, attempt]);

  return (
    <div className="video-frame">
      <video ref={video} muted playsInline autoPlay controls={controls} aria-label={label} />
      {state === 'loading' ? (
        <div className="video-overlay">
          <LoadingState compact label={t('live.connecting')} />
        </div>
      ) : null}
      {state === 'error' ? (
        <div className="video-overlay" role="status">
          <Icon name="alert" size={20} />
          <span>{error || t('live.lost')}</span>
        </div>
      ) : null}
    </div>
  );
}

/**
 * Live video of a camera that is not set up yet, so that the person setting it up can see which one it is. It signs in with
 * `credentials` without saving them, and tries again only when `attempt` changes, so that a wrong password is not repeated.
 * Without credentials it tries the stored ones, or no sign-in, and shows `hint` when the camera refuses.
 */
export function CameraPreview({ cameraId, credentials, attempt, hint, label }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const video = useRef(null);
  const [state, setState] = useState('loading');
  const [error, setError] = useState(null);
  const credentialsRef = useRef(credentials);
  credentialsRef.current = credentials;

  useEffect(() => {
    let live = true;
    let stream = null;
    const element = video.current;
    const tried = credentialsRef.current;
    setState('loading');
    setError(null);

    const fail = (message) => {
      if (!live) return;
      setState('error');
      setError(message);
    };
    const onPlaying = () => live && setState('playing');
    element.addEventListener('playing', onPlaying);

    (async () => {
      try {
        const link = await apiClient.previewCamera(cameraId, tried);
        if (!live) return;
        stream = await openStream(element, apiClient.mediaUrl(link), { live: true, onFatal: () => fail(t('cameras.previewStopped')) });
        if (!live) {
          stream.destroy();
          return;
        }
        element.play().catch(() => {});
      } catch (err) {
        fail(tried.Password ? describeError(t, err) : hint);
      }
    })();

    return () => {
      live = false;
      element.removeEventListener('playing', onPlaying);
      if (stream) stream.destroy();
    };
  }, [apiClient, cameraId, attempt, hint, t]);

  return (
    <div className="video-frame camera-preview">
      <video ref={video} muted playsInline autoPlay aria-label={label} />
      {state === 'loading' ? (
        <div className="video-overlay">
          <LoadingState compact label={t('live.connecting')} />
        </div>
      ) : null}
      {state === 'error' ? (
        <div className="video-overlay" role="status">
          <Icon name="video" size={20} />
          <span>{error}</span>
        </div>
      ) : null}
    </div>
  );
}

/**
 * Plays a saved clip from a temporary link. When playing fails, for example because the connection dropped or the link
 * expired, it asks for a new link and goes on from where it was, a few times before it says so.
 */
export function ClipPlayer({ clipId, label }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const client = useRef(apiClient);
  client.current = apiClient;
  const translate = useRef(t);
  translate.current = t;
  const resumeAt = useRef(0);
  const failures = useRef(0);
  const [url, setUrl] = useState(null);
  const [error, setError] = useState(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    resumeAt.current = 0;
    failures.current = 0;
  }, [clipId]);

  useEffect(() => {
    let live = true;
    setUrl(null);
    setError(null);
    client.current
      .linkClip(clipId)
      .then((link) => live && setUrl(client.current.mediaUrl(link)))
      .catch((err) => live && setError(describeError(translate.current, err)));
    return () => {
      live = false;
    };
  }, [clipId, attempt]);

  useEffect(() => {
    if (!error || !url || failures.current >= MAX_RELINKS) return undefined;
    const timer = setTimeout(() => setAttempt((a) => a + 1), retryDelay(failures.current));
    failures.current += 1;
    return () => clearTimeout(timer);
  }, [error, url]);

  const onError = (e) => {
    resumeAt.current = e.currentTarget.currentTime || resumeAt.current;
    setError(t('clips.playFailed'));
  };
  const onMetadata = (e) => {
    if (resumeAt.current > 0) e.currentTarget.currentTime = resumeAt.current;
  };
  const onPlaying = () => {
    failures.current = 0;
  };
  const retry = () => {
    failures.current = 0;
    setAttempt((a) => a + 1);
  };

  return (
    <div className="video-frame">
      {url && !error ? (
        <video key={url} src={url} controls autoPlay playsInline preload="auto" aria-label={label} onError={onError} onLoadedMetadata={onMetadata} onPlaying={onPlaying} />
      ) : null}
      {!url && !error ? (
        <div className="video-overlay">
          <LoadingState compact />
        </div>
      ) : null}
      {error ? (
        <div className="video-overlay" role="alert">
          <Icon name="alert" size={20} />
          <span>{error}</span>
          <button type="button" className="button button-secondary button-sm" onClick={retry}>
            {t('common.retry')}
          </button>
        </div>
      ) : null}
    </div>
  );
}
