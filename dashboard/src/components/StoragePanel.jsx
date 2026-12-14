import { Link } from 'react-router-dom';
import Icon from './Icon';
import { useLocale } from '../i18n';
import { formatBytes, formatNumber, formatSpan } from '../i18n/formatters';

/** Hours rounded to whole days from two days up, and to whole hours below, so that formatSpan reads well. */
function roughHours(hours) {
  return hours >= 48 ? Math.round(hours / 24) * 24 : Math.max(1, Math.round(hours));
}

/**
 * Disk space that video and clips use, what is free, and how long each is kept. Below that, an estimate of the space that
 * keeping video takes at the rate it arrives now, and whether it fits.
 */
function StoragePanel({ overview, info }) {
  const { t, locale } = useLocale();
  const video = Number(overview.RecordingBytes || 0);
  const clips = Number(overview.ClipBytes || 0);
  const free = overview.FreeBytes === null || overview.FreeBytes === undefined ? null : Number(overview.FreeBytes);
  const total = video + clips + (free || 0);
  const share = (n) => (total ? (n / total) * 100 + '%' : '0%');
  const rate = overview.RecordingBytesPerHour === null || overview.RecordingBytesPerHour === undefined ? null : Number(overview.RecordingBytesPerHour);
  const needed = rate === null ? null : Number(overview.RecordingBytesNeeded);
  const available = overview.RecordingBytesAvailable === null || overview.RecordingBytesAvailable === undefined ? null : Number(overview.RecordingBytesAvailable);
  const kept = Number(overview.RecordingRetentionHours || 0);
  const fits = needed === null || available === null ? null : needed <= available;
  // The server counts that video without motion is deleted sooner on some cameras. Older servers only send the rate.
  const hoursAvailable = overview.RecordingHoursAvailable === null || overview.RecordingHoursAvailable === undefined ? null : Number(overview.RecordingHoursAvailable);
  const fitHours = hoursAvailable !== null ? hoursAvailable : rate > 0 && available !== null ? available / rate : 0;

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
      <div className="storage-estimate">
        <h3 className="storage-estimate-title">{t('home.storage.estimateTitle')}</h3>
        {rate === null || !kept ? (
          <p className="muted">{t('home.storage.noRate')}</p>
        ) : (
          <>
            <dl className="storage-list">
              <div>
                <dt>{t('home.storage.arriving')}</dt>
                <dd>{t('home.storage.perHour', { size: formatBytes(rate, locale) })}</dd>
                <dd className="muted">{t('home.storage.perDay', { size: formatBytes(rate * 24, locale) })}</dd>
              </div>
              <div>
                <dt>{t('home.storage.needed', { time: formatSpan(kept, locale) })}</dt>
                <dd>{formatBytes(needed, locale)}</dd>
                {available !== null ? <dd className="muted">{t('home.storage.available', { size: formatBytes(available, locale) })}</dd> : null}
              </div>
            </dl>
            {fits !== null ? (
              <p className={'storage-status ' + (fits ? 'storage-fits' : 'storage-short')} role="status">
                <Icon name={fits ? 'check' : 'alert'} size={16} />
                <span>
                  {fits
                    ? t('home.storage.fits', { size: formatBytes(available - needed, locale) })
                    : t('home.storage.short', { time: formatSpan(roughHours(fitHours), locale) })}
                </span>
              </p>
            ) : null}
          </>
        )}
      </div>
    </section>
  );
}

export default StoragePanel;
