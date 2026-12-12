import { useAuth } from '../context/AuthContext';
import { useTranslation } from 'react-i18next';
import ResourceView from '../components/ResourceView';
import StatusBadge from '../components/StatusBadge';
import { roleKey } from '../utils/labels';

/** People who can sign in. */
function UsersView() {
  const { t } = useTranslation();
  const { isAdmin } = useAuth();
  return (
    <ResourceView
      collection="users"
      title={t('nav.users')}
      summary={t('users.summary')}
      resource="User"
      nameOf={(u) => u.Email || u.Id}
      isLocked={(u) => u.IsAdmin && !isAdmin}
      deleteMessage={t('users.deleteHelp')}
      blank={{ Email: '', FirstName: '', LastName: '', Password: '', IsTenantAdmin: false, IsAdmin: false, Active: true }}
      toBody={(v) => ({ ...v, Password: v.Password || null })}
      filters={[
        {
          name: 'active',
          label: t('status.active'),
          options: [
            { value: 'true', label: t('common.yes') },
            { value: 'false', label: t('common.no') }
          ]
        }
      ]}
      fields={[
        { name: 'Email', label: t('login.email'), type: 'email', required: true },
        { name: 'Password', label: t('login.password'), type: 'password', required: true, createOnly: true, help: t('account.tooShort') },
        { name: 'Password', label: t('users.newPassword'), type: 'password', editOnly: true, help: t('users.newPasswordHelp') },
        { name: 'FirstName', label: t('users.firstName') },
        { name: 'LastName', label: t('users.lastName') },
        { name: 'IsTenantAdmin', label: t('roles.tenantAdmin'), type: 'bool', help: t('users.tenantAdminHelp') },
        ...(isAdmin ? [{ name: 'IsAdmin', label: t('roles.admin'), type: 'bool', help: t('users.adminHelp') }] : []),
        { name: 'Active', label: t('status.active'), type: 'bool' }
      ]}
      columns={[
        { key: 'Email', label: t('login.email'), pinned: true, render: (u) => <strong>{u.Email}</strong> },
        { key: 'name', label: t('form.name'), render: (u) => [u.FirstName, u.LastName].filter(Boolean).join(' ') },
        { key: 'access', label: t('users.access'), render: (u) => t(roleKey(u)) },
        { key: 'Active', label: t('status.active'), render: (u) => <StatusBadge kind="active" value={u.Active} /> }
      ]}
    />
  );
}

export default UsersView;
