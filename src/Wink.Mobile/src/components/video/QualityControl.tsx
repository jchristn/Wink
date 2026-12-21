import { useTranslation } from 'react-i18next';
import { VIDEO_QUALITIES, type StreamQuality, type VideoQuality } from '@dashboard/shared/quality';
import { SegmentedControl } from '@/components/ui';

/** Pick Auto, High, or Low. `playing` is the quality that plays now, shown next to Auto so the person sees what Auto chose. */
export function QualityControl({ value, onChange, playing }: { value: VideoQuality; onChange: (value: VideoQuality) => void; playing?: StreamQuality | null }) {
  const { t } = useTranslation();
  const label = (q: VideoQuality) => (q === 'auto' && value === 'auto' && playing ? t('live.auto') + ' (' + t('live.' + playing) + ')' : t('live.' + q));
  return <SegmentedControl label={t('live.quality')} value={value} onChange={onChange} options={VIDEO_QUALITIES.map((q) => ({ value: q, label: label(q), testID: 'quality-' + q }))} />;
}
