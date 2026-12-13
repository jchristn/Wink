import { NavLink, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { findWorkspace } from '../routes';

/** The tabs of the current workspace, above the page. Shows nothing for a workspace with one page. */
function WorkspaceTabs() {
  const { t } = useTranslation();
  const { pathname } = useLocation();
  const found = findWorkspace(pathname);
  if (!found || found.item.tabs.length < 2) return null;
  return (
    <nav className="tab-list workspace-tabs" aria-label={t(found.item.labelKey)}>
      {found.item.tabs.map((tab) => (
        <NavLink key={tab.id} to={tab.path} className={() => 'tab' + (tab.id === found.tab.id ? ' active' : '')} aria-current={tab.id === found.tab.id ? 'page' : undefined}>
          {t(tab.labelKey)}
        </NavLink>
      ))}
    </nav>
  );
}

export default WorkspaceTabs;
