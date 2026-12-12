import { NavLink } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import Icon from './Icon';
import { APP_VERSION, NAV_GROUPS } from '../routes';
import { useAuth } from '../context/AuthContext';
import { useHealth } from './HealthContext';

/** Grouped navigation with a scrollable list and a stable footer. */
function Sidebar({ collapsed, mobileOpen, onNavigate }) {
  const { t } = useTranslation();
  const { isAdmin, can } = useAuth();
  const { health } = useHealth();
  const groups = NAV_GROUPS.map((g) => ({ ...g, items: g.items.filter((i) => (i.system ? isAdmin : !i.needs || can(...i.needs))) })).filter((g) => g.items.length);
  return (
    <aside className={'sidebar' + (collapsed ? ' collapsed' : '') + (mobileOpen ? ' mobile-open' : '')} aria-label={t('nav.label')}>
      <div className="sidebar-brand">
        <img className="brand-logo logo-for-light" src="/logo-dark.png" alt={t('app.name')} />
        <img className="brand-logo logo-for-dark" src="/logo-light.png" alt={t('app.name')} />
        <img className="brand-glyph" src="/favicon.ico" alt={t('app.name')} />
      </div>
      <nav className="sidebar-nav">
        {groups.map((group) => (
          <div key={group.id} className="nav-group">
            {group.labelKey ? <div className="nav-group-label">{t(group.labelKey)}</div> : null}
            <ul>
              {group.items.map((item) => (
                <li key={item.id}>
                  <NavLink
                    to={item.path}
                    className={({ isActive }) => 'nav-item' + (isActive ? ' active' : '')}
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
      </div>
    </aside>
  );
}

export default Sidebar;
