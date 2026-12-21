import { Link, NavLink, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Icon from './Icon';
import { APP_VERSION, NAV_GROUPS, findWorkspace } from '../routes';
import Brand from './Brand';
import ProjectLinks from './ProjectLinks';
import { useHealth } from './HealthContext';

/** Grouped navigation with a scrollable list and a stable footer. */
function Sidebar({ collapsed, mobileOpen, onNavigate }) {
  const { t } = useTranslation();
  const { health } = useHealth();
  const { pathname } = useLocation();
  const current = findWorkspace(pathname);
  return (
    <aside className={'sidebar' + (collapsed ? ' collapsed' : '') + (mobileOpen ? ' mobile-open' : '')} aria-label={t('nav.label')}>
      <Link to="/dashboard/home" className="sidebar-brand" title={t('nav.home')} onClick={onNavigate}>
        <Brand />
        <Brand glyph />
      </Link>
      <nav className="sidebar-nav">
        {NAV_GROUPS.map((group) => (
          <div key={group.id} className="nav-group">
            {group.labelKey ? <div className="nav-group-label">{t(group.labelKey)}</div> : null}
            <ul>
              {group.items.map((item) => (
                <li key={item.id}>
                  <NavLink
                    to={item.tabs[0].path}
                    className={() => 'nav-item' + (current && current.item.id === item.id ? ' active' : '')}
                    aria-current={current && current.item.id === item.id ? 'page' : undefined}
                    title={collapsed ? t(item.labelKey) : undefined}
                    onClick={onNavigate}
                  >
                    <Icon name={item.icon} size={18} />
                    <span className="nav-text">{t(item.labelKey)}</span>
                  </NavLink>
                </li>
              ))}
            </ul>
          </div>
        ))}
      </nav>
      <div className="sidebar-footer">
        <span className="sidebar-version">{t('app.versionLabel', { version: (health && health.Version) || APP_VERSION })}</span>
        <span className="badge badge-warning badge-xs">{t('app.alpha')}</span>
        <span className="sidebar-links">
          <ProjectLinks />
        </span>
      </div>
    </aside>
  );
}

export default Sidebar;
