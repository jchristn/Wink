import { useEffect, useId, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatDateTime } from '../i18n/formatters';
import CopyButton from './CopyButton';
import Icon from './Icon';
import Modal from './Modal';
import { ErrorBanner, LoadingState, Notice } from './States';
import { shareUrl } from '../utils/clips';

/**
 * The public link of a clip. Opening it shares a clip that is not shared yet. Anyone with the link can watch and download the
 * clip without signing in, until it is no longer shared or the clip is deleted.
 */
function ShareClipModal({ clip, onClose, onChange }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const ids = useId();
  const [current, setCurrent] = useState(clip);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(null);
  const clipId = clip && clip.Id;

  useEffect(() => {
    setCurrent(clip);
    setError(null);
    if (!clip || clip.ShareToken) return undefined;
    let live = true;
    setBusy(true);
    apiClient
      .shareClip(clip.Id)
      .then((shared) => {
        if (!live) return;
        setCurrent(shared);
        if (onChange) onChange(shared);
      })
      .catch((err) => live && setError(err))
      .finally(() => live && setBusy(false));
    return () => {
      live = false;
    };
    // Only another clip shares again: a new object for the same clip must not.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [apiClient, clipId]);

  const stop = async () => {
    setBusy(true);
    setError(null);
    try {
      const unshared = await apiClient.unshareClip(current.Id);
      if (onChange) onChange(unshared);
      onClose();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  };

  const url = current && current.ShareToken ? shareUrl(current.ShareToken) : '';
  return (
    <Modal
      open={!!clip}
      onClose={onClose}
      title={t('share.title')}
      subtitle={current ? (current.Name === current.CameraName ? current.Name : current.Name + ', ' + current.CameraName) : ''}
      footer={
        <>
          <button type="button" className="button button-link danger" onClick={stop} disabled={busy || !url}>
            <Icon name="close" />
            {t('share.stop')}
          </button>
          <button type="button" className="button button-primary" onClick={onClose}>
            {t('common.close')}
          </button>
        </>
      }
    >
      {busy && !url ? <LoadingState compact label={t('share.making')} /> : null}
      {error ? <ErrorBanner error={error} titleKey="share.failed" /> : null}
      {url ? (
        <div className="share-link">
          <label htmlFor={ids + 'url'} className="field-label">
            {t('share.link')}
          </label>
          <div className="share-link-row">
            <input id={ids + 'url'} value={url} readOnly dir="ltr" onFocus={(e) => e.target.select()} />
            <CopyButton value={url} label={t('share.copy')} showText />
            <a className="button button-secondary button-sm" href={url} target="_blank" rel="noopener noreferrer">
              <Icon name="external" />
              {t('share.open')}
            </a>
          </div>
          <p className="help-text">
            {t('share.help')}{' '}
            {current.ExpiresUtc ? t('share.expires', { time: formatDateTime(current.ExpiresUtc, locale, { dateStyle: 'medium' }) }) : null}
          </p>
          {current.Status === 'Processing' ? <p className="help-text">{t('share.processing')}</p> : null}
          <Notice tone="info" icon="globe">
            {t('share.outside')}
          </Notice>
        </div>
      ) : null}
    </Modal>
  );
}

export default ShareClipModal;
