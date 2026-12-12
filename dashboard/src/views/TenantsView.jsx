import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import ResourceView from '../components/ResourceView';
import StatusBadge from '../components/StatusBadge';
import CopyableId from '../components/CopyableId';

/** Homes or sites kept apart on one server. For system administrators. */
function TenantsView() {
  const { t } = useTranslation();
  const { principal, switchTenant } = useAuth();
  return (
    <ResourceView
      collection="tenants"
      title={t('nav.tenants')}
      summary={t('tenants.summary')}
      adminOnly
      operations={{ create: 'Admin', update: 'Admin', remove: 'Admin' }}
      deleteMessage={t('tenants.deleteHelp')}
      blank={{ Name: '', Active: true }}
      fields={[
        { name: 'Name', label: t('form.name'), required: true },
        { name: 'Active', label: t('status.active'), type: 'bool' }
      ]}
      columns={[
        { key: 'Name', label: t('form.name'), pinned: true, render: (x) => <strong>{x.Name}</strong> },
        { key: 'TenantId', label: t('login.tenant'), render: (x) => <CopyableId value={x.Id} /> },
        { key: 'Active', label: t('status.active'), render: (x) => <StatusBadge kind="active" value={x.Active} /> }
      ]}
      extraActions={(x) => [{ id: 'open', label: t('tenants.open'), icon: 'external', disabled: !!principal && principal.TenantId === x.Id, onClick: () => switchTenant(x.Id) }]}
    />
  );
}

export default TenantsView;
