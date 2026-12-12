import { Link } from 'react-router-dom';
import { useLocale } from '../i18n';
import { formatBytes, formatNumber, formatSpan } from '../i18n/formatters';

/** Disk space that video and clips use, what is free, and how long each is kept. */
function StoragePanel({ overview, info }) {
  const { t, locale } = useLocale();
  const video = Number(overview.RecordingBytes || 0);
  const clips = Number(overview.ClipBytes || 0);
  const free = overview.FreeBytes === null || overview.FreeBytes === undefined ? null : Number(overview.FreeBytes);
  const total = video + clips + (free || 0);
  const share = (n) => (total ? (n / total) * 100 + '%' : '0%');

  return (
    <section className="panel" aria-labelledby="storage-title">
      <div className="panel-header">
        <h2 id="storage-title" className="panel-title">
          {t('home.storage.title')}
        </h2>
        <Link to="/dashboard/settings#storage" className="button button-link button-sm">
          {t('home.storage.change')}
        </Link>
      </div>
      {free !== null ? (
        <>
          <p className="storage-free">
            <strong>{formatBytes(free, locale)}</strong> {t('home.storage.free')}
          </p>
          <div className="storage-bar" aria-hidden="true">
            {video ? <span className="storage-video" style={{ width: share(video) }} /> : null}
            {clips ? <span className="storage-clips" style={{ width: share(clips) }} /> : null}
          </div>
        </>
      ) : null}
      <dl className="storage-list">
        <div>
          <dt>
            <span className="storage-key storage-video" aria-hidden="true" />
            {t('nav.footage')}
          </dt>
          <dd>{formatBytes(video, locale)}</dd>
          {info ? <dd className="muted">{t('storage.videoKept', { time: formatSpan(info.RecordingRetentionHours, locale) })}</dd> : null}
        </div>
        <div>
          <dt>
            <span className="storage-key storage-clips" aria-hidden="true" />
            {t('nav.clips') + ' (' + formatNumber(overview.ClipsTotal, locale) + ')'}
          </dt>
          <dd>{formatBytes(clips, locale)}</dd>
          {info ? <dd className="muted">{info.ClipRetentionDays ? t('storage.clipsKept', { time: formatSpan(info.ClipRetentionDays * 24, locale) }) : t('storage.clipsKeptForGood')}</dd> : null}
        </div>
      </dl>
    </section>
  );
}

export default StoragePanel;
