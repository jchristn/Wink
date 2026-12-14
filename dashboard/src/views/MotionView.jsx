import { useId } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useLocale } from '../i18n';
import { formatDateTime } from '../i18n/formatters';
import PageHeader from '../components/PageHeader';
import Tabs from '../components/Tabs';
import RecentMotion from '../components/RecentMotion';
import MotionHeatmap from '../components/MotionHeatmap';
import Icon from '../components/Icon';
import useCameras from '../hooks/useCameras';
import { MOTION_RANGES, isMotionRangeId, isTime } from '../shared/motion';

const TABS = ['recent', 'heatmap'];

/**
 * Recent motion as pictures, and a heatmap of motion per camera over the last hour, day, or week. The tab and the filters
 * live in the address (tab, range, camera, fromUtc, toUtc), so a link opens the same view.
 */
function MotionView() {
  const { t, locale } = useLocale();
  const ids = useId();
  const [search, setSearch] = useSearchParams();
  const { cameras, nameOf } = useCameras();

  const tab = TABS.includes(search.get('tab')) ? search.get('tab') : 'recent';
  const rangeId = isMotionRangeId(search.get('range')) ? search.get('range') : 'day';
  const cameraId = search.get('camera') || '';
  const fromUtc = isTime(search.get('fromUtc')) ? search.get('fromUtc') : null;
  const toUtc = fromUtc && isTime(search.get('toUtc')) ? search.get('toUtc') : null;

  const update = (changes) =>
    setSearch(
      (prev) => {
        const next = new URLSearchParams(prev);
        for (const [key, value] of Object.entries(changes)) {
          if (value === null || value === undefined || value === '') next.delete(key);
          else next.set(key, value);
        }
        return next;
      },
      { replace: true }
    );

  const select = (id, window) => {
    if (!window) return;
    update({ tab: null, camera: id, fromUtc: window.fromUtc, toUtc: window.toUtc });
  };

  const filters = (
    <div className="motion-filters">
      <div className="form-field form-field-xs">
        <label htmlFor={ids + 'camera'} className="field-label">
          {t('cameras.camera')}
        </label>
        <select id={ids + 'camera'} value={cameraId} onChange={(e) => update({ camera: e.target.value })}>
          <option value="">{t('cameras.all')}</option>
          {cameras.map((c) => (
            <option key={c.Id} value={c.Id}>
              {c.Name}
            </option>
          ))}
        </select>
      </div>
      <div className="form-field form-field-xs">
        <span className="field-label" id={ids + 'range'}>
          {t('chart.range')}
        </span>
        <div className="segmented" role="group" aria-labelledby={ids + 'range'}>
          {MOTION_RANGES.map((r) => (
            <button
              key={r.id}
              type="button"
              className={'segment' + (rangeId === r.id && !(tab === 'recent' && fromUtc) ? ' active' : '')}
              aria-pressed={rangeId === r.id && !(tab === 'recent' && fromUtc)}
              onClick={() => update({ range: r.id === 'day' ? null : r.id, fromUtc: null, toUtc: null })}
            >
              {t('chart.ranges.' + r.id)}
            </button>
          ))}
        </div>
      </div>
    </div>
  );

  return (
    <div className="view">
      <PageHeader title={t('nav.motion')} summary={t('motion.summary')} />
      <Tabs
        tabs={TABS.map((id) => ({ id, label: t('motion.tabs.' + id) }))}
        active={tab}
        onChange={(id) => update({ tab: id === 'recent' ? null : id })}
        label={t('motion.tabs.label')}
      >
        {filters}
        {tab === 'recent' && fromUtc ? (
          <div className="motion-window">
            <Icon name="filter" size={14} />
            <span>
              {t('motion.between', {
                from: formatDateTime(fromUtc, locale, { dateStyle: 'medium', timeStyle: 'short' }),
                to: formatDateTime(toUtc || Date.now(), locale, { timeStyle: 'short' })
              })}
            </span>
            <button type="button" className="button button-link button-sm" onClick={() => update({ fromUtc: null, toUtc: null })}>
              {t('motion.showRange')}
            </button>
          </div>
        ) : null}
        {tab === 'recent' ? (
          <RecentMotion rangeId={rangeId} cameraId={cameraId} fromUtc={fromUtc} toUtc={toUtc} nameOf={nameOf} />
        ) : (
          <MotionHeatmap rangeId={rangeId} cameraId={cameraId} onSelect={select} />
        )}
      </Tabs>
    </div>
  );
}

export default MotionView;
