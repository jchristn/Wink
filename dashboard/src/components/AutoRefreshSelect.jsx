import { useId } from 'react';
import { useLocale } from '../i18n';
import Icon from './Icon';
import { useAutoRefresh } from '../context/AutoRefreshContext';
import { AUTO_REFRESH_SECONDS } from '../shared/autoRefresh';

/** How often the page on screen loads its data again: None, or every 15 to 300 seconds. Shown in every page header. */
function AutoRefreshSelect() {
  const { t } = useLocale();
  const id = useId();
  const auto = useAutoRefresh();
  if (!auto) return null;
  return (
    <div className="auto-refresh" title={t('autoRefresh.help')}>
      <label htmlFor={id} className="sr-only">
        {t('autoRefresh.label')}
      </label>
      <Icon name="refresh" />
      <select id={id} className="select-compact" value={auto.seconds} onChange={(e) => auto.setSeconds(Number(e.target.value))} data-testid="auto-refresh">
        {AUTO_REFRESH_SECONDS.map((s) => (
          <option key={s} value={s}>
            {s ? t('autoRefresh.every', { count: s }) : t('autoRefresh.none')}
          </option>
        ))}
      </select>
    </div>
  );
}

export default AutoRefreshSelect;
