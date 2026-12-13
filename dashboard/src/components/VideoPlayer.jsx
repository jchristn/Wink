import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { LoadingState } from './States';
import Icon from './Icon';
import { describeError } from '../utils/errors';

const RETRY_MS = 5000;

/**
 * Play a live HLS link in a video element, with hls.js or natively in Safari. Returns the hls.js instance to destroy, or null.
 */
async function playLive(element, url, isLive, onFatal, onError) {
  const { default: Hls } = await import('hls.js');
  if (!isLive()) return null;
  let hls = null;
  if (Hls.isSupported()) {
    hls = new Hls({
      liveSyncDurationCount: 2,
      maxBufferLength: 10,
      backBufferLength: 10
    });
    hls.on(Hls.Events.ERROR, (_, data) => data.fatal && onFatal());
    hls.loadSource(url);
    hls.attachMedia(element);
  } else {
    element.addEventListener('error', onError);
    element.src = url;
  }
  await element.play().catch(() => {});
  return hls;
}

/**
 * Live HLS player. It asks the server for a temporary link, plays it with hls.js (or natively in Safari), and asks for a
 * new link when the stream fails or the link expires.
 */
export function LivePlayer({ cameraId, quality = 'low', controls = false, label }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const video = useRef(null);
  const [state, setState] = useState('loading');
  const [error, setError] = useState(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let live = true;
    let hls = null;
    let timer = null;
    const element = video.current;

    const fail = (message) => {
      if (!live || timer) return;
      setState('error');
      setError(message);
      timer = setTimeout(() => live && setAttempt((a) => a + 1), RETRY_MS);
    };
    const onPlaying = () => live && setState('playing');
    const onError = () => fail(null);
    element.addEventListener('playing', onPlaying);

    (async () => {
      try {
        const link = await apiClient.startLive(cameraId, quality);
        if (!live) return;
        hls = await playLive(
          element,
          apiClient.mediaUrl(link),
          () => live,
          () => fail(null),
          onError
        );
      } catch (err) {
        fail(describeError(t, err));
      }
    })();

    return () => {
      live = false;
      clearTimeout(timer);
      element.removeEventListener('playing', onPlaying);
      element.removeEventListener('error', onError);
      if (hls) hls.destroy();
      element.removeAttribute('src');
      element.load();
    };
  }, [apiClient, cameraId, quality, attempt, t]);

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
    let hls = null;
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
    const onError = () => fail(t('cameras.previewStopped'));
    element.addEventListener('playing', onPlaying);

    (async () => {
      try {
        const link = await apiClient.previewCamera(cameraId, tried);
        if (!live) return;
        hls = await playLive(
          element,
          apiClient.mediaUrl(link),
          () => live,
          () => fail(t('cameras.previewStopped')),
          onError
        );
      } catch (err) {
        fail(tried.Password ? describeError(t, err) : hint);
      }
    })();

    return () => {
      live = false;
      element.removeEventListener('playing', onPlaying);
      element.removeEventListener('error', onError);
      if (hls) hls.destroy();
      element.removeAttribute('src');
      element.load();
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

/** Plays a saved clip from a temporary link. */
export function ClipPlayer({ clipId, label }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const [url, setUrl] = useState(null);
  const [error, setError] = useState(null);

  useEffect(() => {
    let live = true;
    setUrl(null);
    setError(null);
    apiClient
      .linkClip(clipId)
      .then((link) => live && setUrl(apiClient.mediaUrl(link)))
      .catch((err) => live && setError(describeError(t, err)));
    return () => {
      live = false;
    };
  }, [apiClient, clipId, t]);

  return (
    <div className="video-frame">
      {url && !error ? <video key={url} src={url} controls autoPlay playsInline aria-label={label} onError={() => setError(t('clips.playFailed'))} /> : null}
      {!url && !error ? (
        <div className="video-overlay">
          <LoadingState compact />
        </div>
      ) : null}
      {error ? (
        <div className="video-overlay" role="alert">
          <Icon name="alert" size={20} />
          <span>{error}</span>
        </div>
      ) : null}
    </div>
  );
}
