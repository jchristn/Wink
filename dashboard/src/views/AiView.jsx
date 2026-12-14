import { useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatDuration, formatNumber } from '../i18n/formatters';
import { useAutoRefreshTick } from '../context/AutoRefreshContext';
import PageHeader from '../components/PageHeader';
import ActionMenu from '../components/ActionMenu';
import AiConnectionModal from '../components/AiConnectionModal';
import ConfirmModal from '../components/ConfirmModal';
import Icon from '../components/Icon';
import { JsonViewerModal } from '../components/JsonViewer';
import StatusBadge from '../components/StatusBadge';
import { ErrorBanner, LoadingState } from '../components/States';
import useRemote from '../hooks/useRemote';
import { describeError } from '../utils/errors';

const KINDS = ['Endpoint', 'Harness'];

/** AI services and programs that Wink can use. Two lists, because a service needs an address and a program needs a login. */
function AiView() {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const catalog = useRemote(() => apiClient.getAiCatalog(), [apiClient]);
  const list = useRemote(() => apiClient.listAiConnections(), [apiClient]);
  useAutoRefreshTick(list.reload);
  const [form, setForm] = useState(null);
  const [json, setJson] = useState(null);
  const [doomed, setDoomed] = useState(null);
  const [deleteError, setDeleteError] = useState(null);
  const [tests, setTests] = useState({});
  const providers = (catalog.data && catalog.data.Providers) || [];
  const connections = (list.data && list.data.items) || [];
  const nameOf = (id) => (providers.find((p) => p.Provider === id) || { Name: id }).Name;

  const test = async (connection) => {
    setTests((all) => ({ ...all, [connection.Id]: { busy: true } }));
    let result;
    try {
      result = await apiClient.testAiConnection(connection.Id);
    } catch (err) {
      result = { Success: false, Message: describeError(t, err) };
    }
    setTests((all) => ({ ...all, [connection.Id]: result }));
  };

  const remove = async () => {
    try {
      await apiClient.remove('ai/connections', doomed.Id);
      setDoomed(null);
      list.reload();
    } catch (err) {
      setDeleteError(describeError(t, err));
    }
  };

  const card = (c) => {
    const result = tests[c.Id];
    return (
      <li key={c.Id} className="panel ai-card">
        <div className="ai-card-head">
          <div>
            <h3>{c.Name}</h3>
            <p className="muted">{[nameOf(c.Provider) !== c.Name ? nameOf(c.Provider) : null, c.Model].filter(Boolean).join(' · ')}</p>
          </div>
          <StatusBadge kind="active" value={c.Active} />
          <ActionMenu
            label={t('ai.menuOf', { name: c.Name })}
            items={[
              { id: 'edit', label: t('form.edit'), icon: 'edit', onClick: () => setForm({ kind: c.Kind, connection: c }) },
              { id: 'json', label: t('common.viewJson'), icon: 'code', onClick: () => setJson(c) },
              {
                id: 'delete',
                label: t('common.delete'),
                icon: 'trash',
                danger: true,
                onClick: () => {
                  setDeleteError(null);
                  setDoomed(c);
                }
              }
            ]}
          />
        </div>
        <p className="help-text ai-secrets">
          <Icon name={c.SecretNames.length ? 'lock' : 'key'} size={14} />
          {c.SecretNames.length ? t('ai.secretsStored', { value: formatNumber(c.SecretNames.length, locale) }) : t('ai.noSecrets')}
        </p>
        <div className="button-row">
          <button type="button" className="button button-secondary button-sm" onClick={() => test(c)} disabled={!!(result && result.busy)}>
            <Icon name="zap" />
            {result && result.busy ? t('ai.testing') : t('ai.test')}
          </button>
          <button type="button" className="button button-link button-sm" onClick={() => setForm({ kind: c.Kind, connection: c })}>
            {t('form.edit')}
          </button>
        </div>
        {result && !result.busy ? (
          <p className={'ai-result ' + (result.Success ? 'is-good' : 'is-bad')} role="status">
            <Icon name={result.Success ? 'check' : 'alert'} />
            <span>{(result.Success ? t('ai.testPassed', { time: formatDuration(result.DurationMs, locale) }) : t('ai.testFailed')) + (result.Message ? ' ' + result.Message : '')}</span>
          </p>
        ) : null}
      </li>
    );
  };

  return (
    <div className="view">
      <PageHeader title={t('ai.title')} summary={t('ai.summary')} />
      {catalog.error || list.error ? (
        <ErrorBanner
          error={catalog.error || list.error}
          onRetry={() => {
            catalog.reload();
            list.reload();
          }}
        />
      ) : null}
      {(!catalog.data || !list.data) && !catalog.error && !list.error ? <LoadingState /> : null}
      {catalog.data && list.data
        ? KINDS.map((kind) => {
            const mine = connections.filter((c) => c.Kind === kind);
            const harness = kind === 'Harness';
            const available = providers.filter((p) => p.Kind === kind);
            return (
              <section key={kind} aria-labelledby={'ai-' + kind} className="stack">
                <div className="section-head">
                  <div>
                    <h2 id={'ai-' + kind} className="section-title">
                      {harness ? t('ai.harnesses') : t('ai.endpoints')}
                    </h2>
                    <p className="muted">{harness ? t('ai.harnessesHelp') : t('ai.endpointsHelp')}</p>
                  </div>
                  <button type="button" className="button button-secondary" onClick={() => setForm({ kind, connection: null })} disabled={!available.length}>
                    <Icon name="plus" />
                    {harness ? t('ai.addHarness') : t('ai.addEndpoint')}
                  </button>
                </div>
                {mine.length ? <ul className="ai-list">{mine.map(card)}</ul> : <p className="empty-line">{harness ? t('ai.noHarness') : t('ai.noEndpoint')}</p>}
              </section>
            );
          })
        : null}
      <AiConnectionModal
        kind={form && form.kind}
        connection={form && form.connection}
        providers={providers.filter((p) => form && p.Kind === form.kind)}
        onClose={() => setForm(null)}
        onSaved={(saved) => {
          setForm(null);
          if (saved && saved.Id) setTests((all) => ({ ...all, [saved.Id]: undefined }));
          list.reload();
        }}
      />
      <JsonViewerModal open={!!json} onClose={() => setJson(null)} title={t('ai.title')} subtitle={json && json.Id} value={json} filename={json ? json.Id + '.json' : null} />
      <ConfirmModal open={!!doomed} danger title={t('ai.deleteTitle')} message={doomed ? t('form.deleteOne', { name: doomed.Name }) : ''} detail={t('ai.deleteHelp')} confirmLabel={t('common.delete')} error={deleteError} onCancel={() => setDoomed(null)} onConfirm={remove} />
    </div>
  );
}

export default AiView;
