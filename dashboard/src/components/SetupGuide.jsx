import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import Icon from './Icon';
import usePersistedState from '../hooks/usePersistedState';

/** First steps for whoever sets the server up. Each step ticks itself off; the guide hides when dismissed. */
function SetupGuide({ overview }) {
  const { t } = useTranslation();
  const { canTenantWide } = useAuth();
  const [hidden, setHidden] = usePersistedState('wink.setup.hidden', false);
  if (hidden || !overview || !canTenantWide('Camera', 'Create')) return null;

  const steps = [
    { id: 'camera', done: overview.CamerasTotal > 0, to: '/dashboard/cameras?add=1' },
    { id: 'online', done: overview.CamerasOnline > 0, to: '/dashboard/live' },
    { id: 'recording', done: overview.RecordingsTotal > 0, to: '/dashboard/recordings' },
    { id: 'people', done: false, to: '/dashboard/users', optional: true }
  ];
  const next = steps.find((s) => !s.done);

  return (
    <section className="panel setup-guide" aria-labelledby="setup-title">
      <div className="panel-header">
        <h2 id="setup-title" className="panel-title">
          {t('setup.title')}
        </h2>
        <button type="button" className="button button-link button-sm" onClick={() => setHidden(true)}>
          {t('common.dismiss')}
        </button>
      </div>
      <ol className="setup-steps">
        {steps.map((s, i) => (
          <li key={s.id} className={s.done ? 'done' : ''}>
            <span className="setup-mark" aria-hidden="true">
              {s.done ? <Icon name="check" /> : i + 1}
            </span>
            <span className="setup-text">
              <strong>{t('setup.' + s.id + '.title')}</strong>
              <span className="muted">{t('setup.' + s.id + '.help')}</span>
            </span>
            {s.done ? null : (
              <Link to={s.to} className={'button button-sm ' + (s === next ? 'button-primary' : 'button-secondary')}>
                {t('home.attention.open')}
              </Link>
            )}
          </li>
        ))}
      </ol>
    </section>
  );
}

export default SetupGuide;
