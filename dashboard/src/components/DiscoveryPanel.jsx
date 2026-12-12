import { useId, useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatNumber, formatRelativeTime } from '../i18n/formatters';
import Icon from './Icon';
import { ErrorBanner } from './States';
import { isNetwork, suggestNetwork } from '../shared/network';
import { describeError } from '../utils/errors';

/** A network to offer: the one this page was opened on, or the one the server is on. */
export function guessNetwork(serverUrl, hostname = window.location.hostname) {
  let server = null;
  try {
    server = new URL(serverUrl).hostname;
  } catch {
    // No guess from an address that cannot be read.
  }
  return suggestNetwork(hostname) || suggestNetwork(server) || '';
}

/** Asks which home network the cameras are on. */
function NetworkForm({ initial, busy, onSave, onCancel = null }) {
  const { t } = useLocale();
  const id = useId();
  const [value, setValue] = useState(initial);
  const [error, setError] = useState(null);

  const submit = async (e) => {
    e.preventDefault();
    const networks = value.split(/[\s,;]+/).filter(Boolean);
    if (!networks.length || !networks.every(isNetwork)) return setError(t('discovery.badNetwork'));
    setError(null);
    try {
      await onSave(networks);
    } catch (err) {
      setError(describeError(t, err));
    }
    return undefined;
  };

  return (
    <form className="network-form" onSubmit={submit} noValidate>
      <div className="form-field">
        <label htmlFor={id} className="field-label">
          {t('discovery.network')}
        </label>
        <div className="network-form-row">
          <input id={id} className="mono" value={value} onChange={(e) => setValue(e.target.value)} placeholder="192.168.1.0/24" disabled={busy} aria-invalid={!!error || undefined} aria-describedby={id + 'help'} autoComplete="off" spellCheck={false} />
          <button type="submit" className="button button-primary" disabled={busy}>
            {busy ? t('discovery.searching') : t('discovery.saveNetwork')}
          </button>
          {onCancel ? (
            <button type="button" className="button button-secondary" onClick={onCancel} disabled={busy}>
              {t('common.cancel')}
            </button>
          ) : null}
        </div>
        <p id={id + 'help'} className="help-text">
          {t('discovery.networkHelp')}
        </p>
        {error ? (
          <div className="field-error" role="alert">
            {error}
          </div>
        ) : null}
      </div>
    </form>
  );
}

/** One line on the search for cameras, with a way to search now, and a question when Wink does not know the network. */
function DiscoveryPanel({ discovery }) {
  const { t, locale } = useLocale();
  const { serverUrl } = useAuth();
  const [editing, setEditing] = useState(false);
  const { status, error, searching, search, setNetworks, reload } = discovery;

  if (error) return <ErrorBanner error={error} onRetry={reload} titleKey="discovery.failed" />;
  if (!status) return null;

  if (!status.Enabled) {
    return (
      <div className="discovery-line">
        <Icon name="wifi" size={18} />
        <p>{t('discovery.off')}</p>
        <Link to="/dashboard/settings#discovery" className="button button-secondary button-sm">
          {t('discovery.openSettings')}
        </Link>
      </div>
    );
  }

  if (status.NeedsNetwork) {
    return (
      <section className="panel callout" aria-labelledby="needs-network">
        <h2 id="needs-network" className="panel-title">
          {t('discovery.needsNetwork')}
        </h2>
        <p>{t('discovery.needsNetworkHelp')}</p>
        <NetworkForm initial={guessNetwork(serverUrl)} busy={searching} onSave={setNetworks} />
      </section>
    );
  }

  return (
    <div className="discovery-block">
      <div className="discovery-line" aria-live="polite">
        {searching ? <span className="spinner" aria-hidden="true" /> : <Icon name="wifi" size={18} />}
        <p>
          {searching ? t('discovery.searching') : status.LastRunUtc ? t('discovery.lastSearch', { time: formatRelativeTime(status.LastRunUtc, locale), found: formatNumber(status.CamerasSeen, locale) }) : t('discovery.automatic')}{' '}
          <span className="muted">{status.Networks.length && !searching ? t('discovery.networks', { networks: '⁨' + status.Networks.join(', ') + '⁩' }) : null}</span>
          {status.Message && !searching ? <span className="muted"> {status.Message}</span> : null}
        </p>
        <div className="button-row">
          <button type="button" className="button button-link button-sm" onClick={() => setEditing((e) => !e)} aria-expanded={editing}>
            {t('discovery.changeNetwork')}
          </button>
          <button type="button" className="button button-secondary button-sm" onClick={search} disabled={searching}>
            <Icon name="search" />
            {t('discovery.searchNow')}
          </button>
        </div>
      </div>
      {editing ? (
        <NetworkForm
          initial={status.Networks.join(', ') || guessNetwork(serverUrl)}
          busy={searching}
          onCancel={() => setEditing(false)}
          onSave={async (networks) => {
            await setNetworks(networks);
            setEditing(false);
          }}
        />
      ) : null}
    </div>
  );
}

export default DiscoveryPanel;
