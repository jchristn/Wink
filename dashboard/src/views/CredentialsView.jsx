import { useState } from 'react';
import { useLocale } from '../i18n';
import { formatDateTime, formatRelativeTime } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import Modal from '../components/Modal';
import CopyableId from '../components/CopyableId';
import StatusBadge from '../components/StatusBadge';
import { Notice } from '../components/States';
import { useRoles, useUsers } from '../hooks/useUsers';

/** Access keys for scripts and integrations. The secret is shown once, right after it is made. */
function CredentialsView() {
  const { t, locale } = useLocale();
  const { users, emailOf } = useUsers();
  const roles = useRoles();
  const [created, setCreated] = useState(null);

  return (
    <ResourceView
      collection="credentials"
      title={t('nav.credentials')}
      summary={t('credentials.summary')}
      resource="Credential"
      deleteMessage={t('credentials.deleteHelp')}
      blank={{ Name: '', UserId: '', RoleId: '', ExpiresUtc: null }}
      toBody={(v, isNew) => (isNew ? { Name: v.Name, UserId: v.UserId, RoleId: v.RoleId || null, ExpiresUtc: v.ExpiresUtc || null } : v)}
      onCreated={setCreated}
      fields={[
        { name: 'Name', label: t('form.name'), required: true },
        { name: 'UserId', label: t('credentials.owner'), type: 'select', required: true, createOnly: true, placeholder: t('form.choose'), options: users.map((u) => ({ value: u.Id, label: u.Email })) },
        { name: 'RoleId', label: t('assignments.role'), type: 'select', createOnly: true, placeholder: t('credentials.noRole'), options: roles.map((r) => ({ value: r.Id, label: r.Name })), help: t('credentials.roleHelp') },
        { name: 'ExpiresUtc', label: t('credentials.expires'), type: 'datetime', help: t('credentials.expiresHelp') },
        { name: 'Active', label: t('status.active'), type: 'bool', editOnly: true }
      ]}
      columns={[
        { key: 'Name', label: t('form.name'), pinned: true, render: (c) => <strong>{c.Name}</strong> },
        { key: 'UserId', label: t('credentials.owner'), render: (c) => emailOf(c.UserId) },
        { key: 'AccessKey', label: t('credentials.accessKey'), render: (c) => <CopyableId value={c.AccessKey} /> },
        { key: 'ExpiresUtc', label: t('credentials.expires'), nowrap: true, render: (c) => (c.ExpiresUtc ? formatDateTime(c.ExpiresUtc, locale, { dateStyle: 'short', timeStyle: 'short' }) : t('common.never')) },
        { key: 'LastUsedUtc', label: t('credentials.lastUsed'), nowrap: true, render: (c) => (c.LastUsedUtc ? formatRelativeTime(c.LastUsedUtc, locale) : t('common.never')) },
        { key: 'Active', label: t('status.active'), render: (c) => <StatusBadge kind="active" value={c.Active} /> }
      ]}
    >
      <Modal
        open={!!created}
        onClose={() => setCreated(null)}
        title={t('credentials.createdTitle')}
        footer={
          <button type="button" className="button button-primary" onClick={() => setCreated(null)}>
            {t('common.close')}
          </button>
        }
      >
        {created ? (
          <div className="stack">
            <Notice tone="warning" icon="alert" title={t('credentials.secretOnce')} />
            <dl className="kv-grid">
              <div className="kv-grid-wide">
                <dt>{t('credentials.accessKey')}</dt>
                <dd>
                  <CopyableId value={created.Credential.AccessKey} label={t('common.copy')} />
                </dd>
              </div>
              <div className="kv-grid-wide">
                <dt>{t('credentials.secretKey')}</dt>
                <dd>
                  <CopyableId value={created.SecretKey} label={t('common.copy')} />
                </dd>
              </div>
            </dl>
          </div>
        ) : null}
      </Modal>
    </ResourceView>
  );
}

export default CredentialsView;
