import { useEffect, useId, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatLength } from '../i18n/formatters';
import Icon from './Icon';
import ShareClipModal from './ShareClipModal';
import { ErrorBanner, Notice } from './States';
import { clockTime, timeOnDay } from '../shared/localDay';
import { videoWithin } from '../shared/playback';
import { downloadClip, waitForClip } from '../utils/clips';

/** Exact time of one end of the selection. It is applied when the field is left or Enter is pressed. */
function TimeField({ label, value, onCommit, disabled }) {
  const id = useId();
  const [draft, setDraft] = useState(clockTime(value));
  useEffect(() => setDraft(clockTime(value)), [value]);
  const commit = () => {
    if (!onCommit(draft)) setDraft(clockTime(value));
  };
  return (
    <div className="form-field">
      <label htmlFor={id} className="field-label">
        {label}
      </label>
      <input id={id} type="time" step={1} value={draft} disabled={disabled} onChange={(e) => setDraft(e.target.value)} onBlur={commit} onKeyDown={(e) => e.key === 'Enter' && commit()} />
    </div>
  );
}

/** What to do with the selected part of a day: save it as a clip, download it, share a public link to it, or delete it. */
function RangePanel({ cameraId, dayKey, day, spans, selection, maxMinutes, onChange, onClose, onPlay, onDelete }) {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const ids = useId();
  const [name, setName] = useState('');
  const [busy, setBusy] = useState(null);
  const [error, setError] = useState(null);
  const [saved, setSaved] = useState(null);
  const [sharing, setSharing] = useState(null);
  const abort = useRef(null);
  useEffect(() => () => abort.current && abort.current.abort(), []);
  useEffect(() => {
    setError(null);
    setSaved(null);
  }, [selection.from, selection.to]);

  const length = selection.to - selection.from;
  const video = videoWithin(spans, selection.from, selection.to);
  const tooLong = maxMinutes > 0 && length > maxMinutes * 60000;

  let gap = null;
  if (!video) gap = <span className="text-danger">{t('footage.noVideoInSelection')}</span>;
  else if (video < length - 3000) gap = <span className="text-warning">{t('footage.partlyVideo', { time: formatLength(video, locale) })}</span>;

  const commit = (side) => (text) => {
    const typed = timeOnDay(dayKey, text);
    if (!typed) return false;
    let value = typed.getTime();
    // Midnight as the end means the end of the day.
    if (side === 'to' && value <= day.from) value = day.to;
    const next = { ...selection, [side]: value };
    if (next.from >= next.to) return false;
    onChange(next);
    return true;
  };

  // `then` is 'download' or 'share' to do that with the clip once it is saved.
  const save = async (then) => {
    const download = then === 'download';
    abort.current = new AbortController();
    const { signal } = abort.current;
    setBusy(then || 'save');
    setError(null);
    setSaved(null);
    try {
      const clip = await apiClient.createClip({ CameraId: cameraId, StartUtc: new Date(selection.from).toISOString(), EndUtc: new Date(selection.to).toISOString(), ...(name.trim() ? { Name: name.trim() } : {}) });
      if (download) {
        await waitForClip(apiClient, clip, signal);
        await downloadClip(apiClient, clip.Id);
      }
      setSaved(clip);
      setName('');
      // The link works at once. Its page shows the video as soon as the clip is ready.
      if (then === 'share') setSharing(clip);
    } catch (err) {
      if (err.name !== 'AbortError') setError(err);
    } finally {
      if (!signal.aborted) setBusy(null);
    }
  };

  return (
    <section className="panel range-panel" aria-labelledby={ids + 'title'}>
      <div className="panel-header">
        <h2 id={ids + 'title'} className="panel-title">
          {t('footage.selection')}
        </h2>
        <button type="button" className="icon-button" onClick={onClose} aria-label={t('common.close')} title={t('common.close')}>
          <Icon name="close" />
        </button>
      </div>
      <div className="range-fields">
        <TimeField label={t('filters.from')} value={selection.from} onCommit={commit('from')} disabled={!!busy} />
        <TimeField label={t('filters.to')} value={selection.to} onCommit={commit('to')} disabled={!!busy} />
        <div className="form-field range-name">
          <label htmlFor={ids + 'name'} className="field-label">
            {t('footage.clipName')}
          </label>
          <input id={ids + 'name'} value={name} onChange={(e) => setName(e.target.value)} placeholder={t('footage.clipNameExample')} disabled={!!busy} maxLength={128} autoComplete="off" />
        </div>
      </div>
      <p className="help-text" aria-live="polite">
        {t('footage.length', { time: formatLength(length, locale) })}{' '}
        {gap}{' '}
        {tooLong ? <span className="text-danger">{t('footage.tooLong', { time: formatLength(maxMinutes * 60000, locale) })}</span> : null}
      </p>
      <div className="button-row">
        <button type="button" className="button button-primary" onClick={() => save(null)} disabled={!!busy || !video || tooLong}>
          <Icon name="scissors" />
          {busy === 'save' ? t('common.saving') : t('footage.saveClip')}
        </button>
        <button type="button" className="button button-secondary" onClick={() => save('download')} disabled={!!busy || !video || tooLong}>
          <Icon name="download" />
          {busy === 'download' ? t('footage.preparing') : t('footage.saveAndDownload')}
        </button>
        <button type="button" className="button button-secondary" onClick={() => save('share')} disabled={!!busy || !video || tooLong}>
          <Icon name="share" />
          {busy === 'share' ? t('common.working') : t('footage.shareLink')}
        </button>
        <button type="button" className="button button-secondary" onClick={() => onPlay(selection.from)} disabled={!video}>
          <Icon name="play" />
          {t('footage.playSelection')}
        </button>
        <button type="button" className="button button-link danger range-delete" onClick={onDelete} disabled={!!busy || !video}>
          <Icon name="trash" />
          {t('footage.deleteVideo')}
        </button>
      </div>
      {saved ? (
        <Notice tone="success" icon="check" title={t('footage.clipSaved')}>
          <Link to="/dashboard/clips">{t('footage.openClips')}</Link>
        </Notice>
      ) : null}
      {error ? <ErrorBanner error={error} titleKey="footage.clipFailed" /> : null}
      <ShareClipModal clip={sharing} onClose={() => setSharing(null)} />
    </section>
  );
}

export default RangePanel;
