import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import ResourceView from '../components/ResourceView';
import Modal from '../components/Modal';
import StatusBadge from '../components/StatusBadge';
import Icon from '../components/Icon';
import { ErrorBanner, LoadingState } from '../components/States';
import useRemote from '../hooks/useRemote';

const RESOURCES = ['Camera', 'Recording', 'Event', 'User', 'Credential', 'Session', 'Role', 'Assignment', 'Audit', 'RequestHistory', 'All'];
const OPERATIONS = ['Read', 'Create', 'Update', 'Delete', 'Write', 'Admin', 'All'];
const TYPES = ['Permit', 'Deny'];

/** What a role allows. Built-in roles are shown but cannot be changed. */
function PermissionsModal({ role, editable, onClose }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const [draft, setDraft] = useState({ ResourceType: 'Camera', Operation: 'Read', PermissionType: 'Permit' });
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const list = useRemote(() => apiClient.list('permissions', { roleId: role.Id, maxResults: 1000 }), [apiClient, role.Id]);
  const items = (list.data && list.data.items) || [];

  const run = async (action) => {
    setBusy(true);
    setError(null);
    try {
      await action();
      await list.reload();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  };

  const picker = (key, label, values, prefix) => (
    <label className="form-field form-field-xs">
      <span className="field-label">{label}</span>
      <select className="select-compact" value={draft[key]} onChange={(e) => setDraft({ ...draft, [key]: e.target.value })} disabled={busy}>
        {values.map((v) => (
          <option key={v} value={v}>
            {t(prefix + v)}
          </option>
        ))}
      </select>
    </label>
  );

  return (
    <Modal open onClose={onClose} title={t('roles.permissionsOf', { name: role.Name })} subtitle={role.Description}>
      {list.error ? <ErrorBanner error={list.error} onRetry={list.reload} /> : null}
      {list.loading && !list.data ? <LoadingState compact /> : null}
      {list.data && !items.length ? <p className="muted">{t('roles.noPermissions')}</p> : null}
      <ul className="permission-list">
        {items.map((p) => (
          <li key={p.Id}>
            <StatusBadge tone={p.PermissionType === 'Deny' ? 'danger' : 'success'} label={t('enums.permissionType.' + p.PermissionType)} />
            <span>{t('enums.operation.' + p.Operation) + ': ' + t('enums.resourceType.' + p.ResourceType)}</span>
            {editable ? (
              <button type="button" className="icon-button" disabled={busy} onClick={() => run(() => apiClient.remove('permissions', p.Id))} aria-label={t('common.delete')} title={t('common.delete')}>
                <Icon name="trash" />
              </button>
            ) : null}
          </li>
        ))}
      </ul>
      {editable ? (
        <div className="filter-bar">
          {picker('PermissionType', t('roles.effect'), TYPES, 'enums.permissionType.')}
          {picker('Operation', t('roles.operation'), OPERATIONS, 'enums.operation.')}
          {picker('ResourceType', t('roles.resource'), RESOURCES, 'enums.resourceType.')}
          <button type="button" className="button button-primary button-sm" disabled={busy} onClick={() => run(() => apiClient.create('permissions', { ...draft, RoleId: role.Id, Active: true }))}>
            <Icon name="plus" />
            {t('form.add')}
          </button>
        </div>
      ) : (
        <p className="help-text">{t('roles.builtInHelp')}</p>
      )}
      {error ? <ErrorBanner error={error} /> : null}
    </Modal>
  );
}

/** Roles and their permissions. */
function RolesView() {
  const { t } = useTranslation();
  const { can } = useAuth();
  const [role, setRole] = useState(null);
  const builtIn = (r) => r.IsBuiltIn || !r.TenantId;

  return (
    <ResourceView
      collection="roles"
      title={t('nav.roles')}
      summary={t('roles.summary')}
      resource="Role"
      isLocked={builtIn}
      deleteMessage={t('roles.deleteHelp')}
      blank={{ Name: '', Description: '', Active: true }}
      onCreated={setRole}
      fields={[
        { name: 'Name', label: t('form.name'), required: true },
        { name: 'Description', label: t('form.description'), type: 'textarea', wide: true },
        { name: 'Active', label: t('status.active'), type: 'bool' }
      ]}
      columns={[
        { key: 'Name', label: t('form.name'), pinned: true, render: (r) => <strong>{r.Name}</strong> },
        { key: 'Description', label: t('form.description') },
        { key: 'IsBuiltIn', label: t('roles.builtIn'), render: (r) => <StatusBadge kind="bool" tone="neutral" value={builtIn(r)} /> },
        { key: 'Active', label: t('status.active'), render: (r) => <StatusBadge kind="active" value={r.Active} /> }
      ]}
      extraActions={(r) => [{ id: 'permissions', label: t('roles.permissions'), icon: 'shield', onClick: () => setRole(r) }]}
    >
      {role ? <PermissionsModal role={role} editable={can('Role', 'Admin') && !builtIn(role)} onClose={() => setRole(null)} /> : null}
    </ResourceView>
  );
}

export default RolesView;
