import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';

/** Lets a system administrator work in another tenant. Hidden while there is only one. */
function TenantSelector() {
  const { t } = useTranslation();
  const { apiClient, principal, switchTenant } = useAuth();
  const [tenants, setTenants] = useState([]);
  const current = principal && principal.TenantId;

  useEffect(() => {
    let live = true;
    const load = (e) => {
      if (e && e.detail !== 'tenants') return;
      apiClient
        .list('tenants', { ordering: 'NameAscending', maxResults: 1000 })
        .then((p) => live && setTenants(p.items))
        .catch(() => {});
    };
    load();
    window.addEventListener('wink:changed', load);
    return () => {
      live = false;
      window.removeEventListener('wink:changed', load);
    };
  }, [apiClient]);

  if (tenants.length < 2) return null;
  return (
    <select className="select-compact tenant-select" aria-label={t('topbar.tenant')} title={t('topbar.tenant')} value={current} onChange={(e) => switchTenant(e.target.value)}>
      {tenants.map((x) => (
        <option key={x.Id} value={x.Id}>
          {x.Name}
        </option>
      ))}
    </select>
  );
}

export default TenantSelector;
