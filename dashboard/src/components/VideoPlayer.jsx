import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { LoadingState } from './States';
import Icon from './Icon';
import { describeError } from '../utils/errors';

const RETRY_MS = 5000;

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
        const url = apiClient.mediaUrl(link);
        const { default: Hls } = await import('hls.js');
        if (!live) return;
        if (Hls.isSupported()) {
          hls = new Hls({ liveSyncDurationCount: 2, maxBufferLength: 10, backBufferLength: 10 });
          hls.on(Hls.Events.ERROR, (_, data) => data.fatal && fail(null));
          hls.loadSource(url);
          hls.attachMedia(element);
        } else {
          element.addEventListener('error', onError);
          element.src = url;
        }
        await element.play().catch(() => {});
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

/** Plays one recording from a temporary link, and offers it for download. */
export function RecordingPlayer({ recordingId, startAtSeconds = 0, label }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const [url, setUrl] = useState(null);
  const [error, setError] = useState(null);

  useEffect(() => {
    let live = true;
    setUrl(null);
    setError(null);
    apiClient
      .linkRecording(recordingId)
      .then((link) => live && setUrl(apiClient.mediaUrl(link)))
      .catch((err) => live && setError(describeError(t, err)));
    return () => {
      live = false;
    };
  }, [apiClient, recordingId, t]);

  return (
    <div>
      <div className="video-frame">
        {url ? <video key={url} src={url + (startAtSeconds > 0 ? '#t=' + startAtSeconds : '')} controls autoPlay muted playsInline aria-label={label} onError={() => setError(t('recordings.playFailed'))} /> : null}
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
      {url ? (
        <a className="button button-secondary button-sm video-download" href={url + '?download=true'}>
          <Icon name="download" />
          {t('recordings.download')}
        </a>
      ) : null}
    </div>
  );
}
