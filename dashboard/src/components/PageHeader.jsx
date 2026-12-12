import { useEffect } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Icon from './Icon';

/** Page title, a short summary, and actions, with an optional link back to a list. Also sets document.title. */
function PageHeader({ title, summary = null, actions = null, back = null, children = null }) {
  const { t } = useTranslation();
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
      {actions ? <div className="page-actions">{actions}</div> : null}
    </header>
  );
}

export default PageHeader;
