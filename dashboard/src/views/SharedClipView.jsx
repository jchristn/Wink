import { useEffect, useMemo, useRef, useState } from 'react';
import { useParams } from 'react-router-dom';
import { useTheme } from '../context/ThemeContext';
import { useLocale } from '../i18n';
import { formatBytes, formatDateTime, formatLength } from '../i18n/formatters';
import Brand from '../components/Brand';
import Icon from '../components/Icon';
import LanguageSelector from '../components/LanguageSelector';
import { LoadingState } from '../components/States';
import { WinkClient } from '../shared/client';
import { dashboardUrl } from '../utils/dashboardUrl';
import { MAX_RELINKS, retryDelay } from '../shared/recovery';

// A clip that is still being saved is asked for again this often.
const WAIT_MS = 3000;

/** The public page of a shared clip: anyone with the link can watch and download it, without signing in. */
function SharedClipView() {
  const { t, locale } = useLocale();
  const { theme, toggleTheme } = useTheme();
  const { key } = useParams();
  const client = useMemo(() => new WinkClient(dashboardUrl()), []);
  const [clip, setClip] = useState(null);
  const [error, setError] = useState(null);
  const [broken, setBroken] = useState(false);
  // A dropped connection loads the video again from where it was, a few times before the visitor is told.
  const [reloads, setReloads] = useState(0);
  const resumeAt = useRef(0);
  const reloadTimer = useRef(null);
  useEffect(() => () => clearTimeout(reloadTimer.current), []);
  const onVideoError = (e) => {
    resumeAt.current = e.currentTarget.currentTime || resumeAt.current;
    if (reloads >= MAX_RELINKS) {
      setBroken(true);
      return;
    }
    clearTimeout(reloadTimer.current);
    reloadTimer.current = setTimeout(() => setReloads((n) => n + 1), retryDelay(reloads));
  };
  const onVideoMetadata = (e) => {
    if (resumeAt.current > 0) e.currentTarget.currentTime = resumeAt.current;
  };

  useEffect(() => {
    const abort = new AbortController();
    let timer = null;
    const load = async () => {
      try {
        const next = await client.getSharedClip(key, abort.signal);
        setClip(next);
        setError(null);
        if (next.Status === 'Processing') timer = setTimeout(load, WAIT_MS);
      } catch (err) {
        if (err.name !== 'AbortError') setError(err);
      }
    };
    load();
    return () => {
      abort.abort();
      clearTimeout(timer);
    };
  }, [client, key]);

  useEffect(() => {
    document.title = t('app.documentTitle', { page: clip ? clip.Name : t('share.pageTitle') });
  }, [t, clip]);

  const video = clip && clip.VideoUrl ? client.mediaUrl(clip.VideoUrl) : null;
  const themeLabel = theme === 'dark' ? t('topbar.lightMode') : t('topbar.darkMode');

  let body;
  if (error) {
    const gone = error.status === 404;
    body = (
      <div className="shared-message" role="alert">
        <Icon name={gone ? 'eyeOff' : 'alert'} size={28} />
        <h1>{gone ? t('share.goneTitle') : t('share.loadFailed')}</h1>
        <p className="muted">{gone ? t('share.goneHelp') : t('share.loadFailedHelp')}</p>
      </div>
    );
  } else if (!clip) {
    body = <LoadingState />;
  } else {
    body = (
      <>
        <header className="shared-header">
          <h1 dir="auto">{clip.Name}</h1>
          <p className="muted">
            {clip.CameraName !== clip.Name ? (
              <>
                <span dir="auto">{clip.CameraName}</span>
                {' · '}
              </>
            ) : null}
            {formatDateTime(clip.StartUtc, locale, { dateStyle: 'full', timeStyle: 'medium' })}
            {clip.DurationMs ? ' · ' + formatLength(clip.DurationMs, locale) : null}
          </p>
        </header>
        <div className="video-frame shared-video">
          {video && !broken ? <video key={video + reloads} src={video} controls playsInline preload="metadata" autoPlay={reloads > 0} aria-label={clip.Name} onError={onVideoError} onLoadedMetadata={onVideoMetadata} /> : null}
          {!video && clip.Status === 'Processing' ? (
            <div className="video-overlay" role="status">
              <LoadingState compact label={t('share.preparing')} />
            </div>
          ) : null}
          {clip.Status === 'Failed' || broken ? (
            <div className="video-overlay" role="alert">
              <Icon name="alert" size={22} />
              <span>{clip.Status === 'Failed' ? t('share.failedClip') : t('clips.playFailed')}</span>
            </div>
          ) : null}
        </div>
        <div className="shared-actions">
          {video ? (
            <a className="button button-primary" href={client.downloadUrl(clip.VideoUrl)} download>
              <Icon name="download" />
              {t('share.download')}
            </a>
          ) : null}
          <span className="muted">
            {clip.SizeBytes ? formatBytes(clip.SizeBytes, locale) : null}
            {clip.ExpiresUtc ? (clip.SizeBytes ? ' · ' : '') + t('share.availableUntil', { time: formatDateTime(clip.ExpiresUtc, locale, { dateStyle: 'medium' }) }) : null}
          </span>
        </div>
      </>
    );
  }

  return (
    <div className="shared-page">
      <div className="shared-bar">
        <Brand className="shared-logo" />
        <div className="shared-utilities">
          <LanguageSelector compact />
          <button type="button" className="icon-button" onClick={toggleTheme} aria-label={themeLabel} title={themeLabel}>
            <Icon name={theme === 'dark' ? 'sun' : 'moon'} size={18} />
          </button>
        </div>
      </div>
      <main className="shared-main">{body}</main>
    </div>
  );
}

export default SharedClipView;
