import { useLocale } from '../i18n';
import { formatDateTime } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import StatusBadge from '../components/StatusBadge';

const TYPES = ['LoginSuccess', 'LoginFailure', 'Logout', 'SessionRevoked', 'AuthorizationDenied', 'IdentityChanged', 'SettingsChanged', 'ServerRestart'];
const OUTCOMES = ['Success', 'Failure', 'Denied'];
const TONES = { Success: 'success', Failure: 'warning', Denied: 'danger' };

/** Security record: sign-ins, refusals, and changes to access or settings. Read only. */
function AuditView() {
  const { t, locale } = useLocale();
  return (
    <ResourceView
      collection="audit"
      title={t('nav.audit')}
      summary={t('audit.summary')}
      resource="Audit"
      operations={{}}
      searchable={false}
      filters={[
        { name: 'eventType', label: t('events.type'), options: TYPES.map((v) => ({ value: v, label: t('enums.auditEvent.' + v) })) },
        { name: 'outcome', label: t('audit.outcome'), options: OUTCOMES.map((v) => ({ value: v, label: t('enums.auditOutcome.' + v) })) },
        { name: 'createdAfterUtc', label: t('filters.from'), type: 'datetime' },
        { name: 'createdBeforeUtc', label: t('filters.to'), type: 'datetime' }
      ]}
      columns={[
        { key: 'CreatedUtc', label: t('events.time'), pinned: true, nowrap: true, render: (r) => formatDateTime(r.CreatedUtc, locale, { dateStyle: 'short', timeStyle: 'medium' }) },
        { key: 'EventType', label: t('events.type'), pinned: true, render: (r) => t('enums.auditEvent.' + r.EventType) },
        { key: 'Outcome', label: t('audit.outcome'), render: (r) => <StatusBadge tone={TONES[r.Outcome]} label={t('enums.auditOutcome.' + r.Outcome)} /> },
        { key: 'PrincipalName', label: t('requestHistory.columns.principal'), render: (r) => r.PrincipalName || r.PrincipalId || t('common.unknown') },
        { key: 'Reason', label: t('audit.reason') },
        { key: 'SourceIp', label: t('requestHistory.columns.sourceIp'), mono: true },
        { key: 'Path', label: t('requestHistory.columns.path'), mono: true, defaultHidden: true }
      ]}
    />
  );
}

export default AuditView;
