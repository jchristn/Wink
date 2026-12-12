import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import ResourceView from '../components/ResourceView';
import useCameras from '../hooks/useCameras';
import useRemote from '../hooks/useRemote';
import { useRoles, useUsers } from '../hooks/useUsers';

/** Who holds which role, for everything or for one camera. */
function AssignmentsView() {
  const { t } = useTranslation();
  const { apiClient, can } = useAuth();
  const { users, emailOf } = useUsers();
  const roles = useRoles();
  const { cameras, nameOf } = useCameras();
  const keys = useRemote(() => apiClient.list('credentials', { ordering: 'NameAscending', maxResults: 1000 }), [apiClient], { enabled: can('Credential', 'Read') });
  const credentials = (keys.data && keys.data.items) || [];

  const principal = (a) => {
    if (a.PrincipalType !== 'Credential') return emailOf(a.PrincipalId);
    const key = credentials.find((c) => c.Id === a.PrincipalId);
    return key ? key.Name : a.PrincipalId;
  };
  const roleName = (a) => a.RoleName || (roles.find((r) => r.Id === a.RoleId) || {}).Name || a.RoleId;
  const scope = (a) => (a.Scope === 'Resource' ? nameOf(a.ResourceId) : t('assignments.everything'));

  return (
    <ResourceView
      collection="assignments"
      title={t('nav.assignments')}
      summary={t('assignments.summary')}
      resource="Assignment"
      operations={{ create: 'Admin', remove: 'Admin' }}
      searchable={false}
      nameOf={(a) => principal(a) + ', ' + roleName(a)}
      deleteMessage={t('assignments.deleteHelp')}
      blank={{ PrincipalType: 'User', UserId: '', CredentialId: '', RoleId: '', ResourceId: '' }}
      toBody={(v) => ({
        PrincipalType: v.PrincipalType,
        PrincipalId: v.PrincipalType === 'Credential' ? v.CredentialId : v.UserId,
        RoleId: v.RoleId,
        Scope: v.ResourceId ? 'Resource' : 'Tenant',
        ResourceId: v.ResourceId || null,
        Active: true
      })}
      fields={[
        {
          name: 'PrincipalType',
          label: t('assignments.who'),
          type: 'select',
          options: [
            { value: 'User', label: t('enums.resourceType.User') },
            { value: 'Credential', label: t('enums.resourceType.Credential') }
          ]
        },
        { name: 'UserId', label: t('enums.resourceType.User'), type: 'select', required: true, placeholder: t('form.choose'), showIf: (v) => v.PrincipalType !== 'Credential', options: users.map((u) => ({ value: u.Id, label: u.Email })) },
        { name: 'CredentialId', label: t('enums.resourceType.Credential'), type: 'select', required: true, placeholder: t('form.choose'), showIf: (v) => v.PrincipalType === 'Credential', options: credentials.map((c) => ({ value: c.Id, label: c.Name })) },
        { name: 'RoleId', label: t('assignments.role'), type: 'select', required: true, placeholder: t('form.choose'), options: roles.map((r) => ({ value: r.Id, label: r.Name })) },
        { name: 'ResourceId', label: t('assignments.scope'), type: 'select', placeholder: t('assignments.everything'), options: cameras.map((c) => ({ value: c.Id, label: c.Name })), help: t('assignments.scopeHelp') }
      ]}
      columns={[
        { key: 'PrincipalId', label: t('assignments.who'), pinned: true, render: (a) => <strong>{principal(a)}</strong> },
        { key: 'PrincipalType', label: t('form.type'), render: (a) => t('enums.resourceType.' + a.PrincipalType, { defaultValue: a.PrincipalType }) },
        { key: 'RoleId', label: t('assignments.role'), pinned: true, render: roleName },
        { key: 'Scope', label: t('assignments.scope'), render: scope }
      ]}
    />
  );
}

export default AssignmentsView;
