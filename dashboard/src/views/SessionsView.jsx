import { useLocale } from '../i18n';
import { useAuth } from '../context/AuthContext';
import { formatDateTime, formatRelativeTime } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import StatusBadge from '../components/StatusBadge';
import { useUsers } from '../hooks/useUsers';

/** Where people are signed in, with a way to sign them out. */
function SessionsView() {
  const { t, locale } = useLocale();
  const { principal } = useAuth();
  const { emailOf } = useUsers();
  return (
    <ResourceView
      collection="sessions"
      title={t('nav.sessions')}
      summary={t('sessions.summary')}
      resource="Session"
      operations={{ remove: 'Admin' }}
      searchable={false}
      ordered={false}
      nameOf={(s) => emailOf(s.UserId)}
      isLocked={(s) => !s.Active || !!s.RevokedUtc}
      deleteLabel={t('sessions.revoke')}
      deleteMessage={t('sessions.revokeHelp')}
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
      columns={[
        {
          key: 'UserId',
          label: t('enums.resourceType.User'),
          pinned: true,
          render: (s) => (
            <>
              <strong>{emailOf(s.UserId)}</strong> {principal && s.Id === principal.SessionId ? <span className="badge badge-accent">{t('sessions.current')}</span> : null}
            </>
          )
        },
        { key: 'SourceIp', label: t('requestHistory.columns.sourceIp'), mono: true },
        { key: 'UserAgent', label: t('sessions.device'), className: 'cell-path', render: (s) => <span className="truncate" title={s.UserAgent}>{s.UserAgent}</span> },
        { key: 'LastUsedUtc', label: t('credentials.lastUsed'), nowrap: true, render: (s) => formatRelativeTime(s.LastUsedUtc || s.CreatedUtc, locale) },
        { key: 'ExpiresUtc', label: t('credentials.expires'), nowrap: true, render: (s) => formatDateTime(s.ExpiresUtc, locale, { dateStyle: 'short', timeStyle: 'short' }) },
        { key: 'Active', label: t('status.active'), render: (s) => <StatusBadge kind="active" value={s.Active && !s.RevokedUtc && new Date(s.ExpiresUtc) > new Date()} /> }
      ]}
    />
  );
}

export default SessionsView;
