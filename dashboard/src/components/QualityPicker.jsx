import { useEffect } from 'react';
import { useLocale } from '../i18n';
import { usePersistedState } from '../hooks/usePersistedState';
import { autoQuality, isVideoQuality, VIDEO_QUALITIES } from '../shared/quality';

/** The quality picked for recorded and event video on this device: auto, high, or low. Auto by default. */
export function useVideoQuality(key = 'wink.video.quality') {
  const [saved, setSaved] = usePersistedState(key, 'auto');
  return [isVideoQuality(saved) ? saved : 'auto', setSaved];
}

let hinted = false;

/** Let Auto start low when the browser says the connection is slow or data is to be saved. Once per page load. */
export function useConnectionHint() {
  useEffect(() => {
    if (hinted || typeof navigator === 'undefined') return;
    hinted = true;
    const connection = navigator.connection;
    if (connection) autoQuality.hint(connection.saveData, connection.effectiveType, Date.now());
  }, []);
}

/**
 * Pick Auto, High, or Low. `playing` is the quality that plays now, shown next to Auto so the person sees what Auto chose.
 */
function QualityPicker({ value, onChange, playing = null, className = 'select-compact' }) {
  const { t } = useLocale();
  useConnectionHint();
  const label = (q) => (q === 'auto' && playing ? t('live.auto') + ' (' + t('live.' + playing) + ')' : t('live.' + q));
  return (
    <select className={className} value={value} onChange={(e) => onChange(e.target.value)} aria-label={t('live.quality')} title={value === 'auto' ? t('live.autoHelp') : t('live.quality')}>
      {VIDEO_QUALITIES.map((q) => (
        <option key={q} value={q}>
          {label(q)}
        </option>
      ))}
    </select>
  );
}

export default QualityPicker;
