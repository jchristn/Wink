import { useEffect } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Icon from './Icon';
import AutoRefreshSelect from './AutoRefreshSelect';
import { useAutoRefreshDefault } from '../context/AutoRefreshContext';

/**
 * Page title, a short summary, and actions, with an optional link back to a list. Also sets document.title. Every page
 * shows the auto-refresh choice; `refresh` is the page's own rate in seconds until the person picks one (0 is None), and
 * `autoRefresh={false}` hides it on a page with nothing to load again.
 */
function PageHeader({ title, summary = null, actions = null, back = null, children = null, refresh = 0, autoRefresh = true }) {
  const { t } = useTranslation();
  useAutoRefreshDefault(refresh);
  useEffect(() => {
    document.title = t('app.documentTitle', { page: title });
  }, [t, title]);
  return (
    <header className="page-header">
      <div className="page-header-text">
        {back ? (
          <Link to={back.to} className="page-back">
            <Icon name="chevronLeft" size={14} className="flip-rtl" />
            {back.label}
          </Link>
        ) : null}
        <h1 className="page-title">{title}</h1>
        {summary ? <p className="page-summary">{summary}</p> : null}
        {children}
      </div>
      {actions || autoRefresh ? (
        <div className="page-actions">
          {autoRefresh ? <AutoRefreshSelect /> : null}
          {actions}
        </div>
      ) : null}
    </header>
  );
}

export default PageHeader;
