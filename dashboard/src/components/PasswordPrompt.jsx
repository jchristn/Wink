import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import AccountModal from './AccountModal';
import { Notice } from './States';

const HIDDEN_KEY = 'wink.passwordPrompt.hidden';

function readHidden() {
  try {
    return sessionStorage.getItem(HIDDEN_KEY) === 'true';
  } catch {
    return false;
  }
}

/** Asks for a new password while the account still has the first one. "Later" hides it until the browser tab is closed. */
function PasswordPrompt() {
  const { t } = useTranslation();
  const { principal } = useAuth();
  const [hidden, setHidden] = useState(readHidden);
  const [open, setOpen] = useState(false);
  if (!principal || !principal.PasswordIsDefault) return null;

  const later = () => {
    setHidden(true);
    try {
      sessionStorage.setItem(HIDDEN_KEY, 'true');
    } catch {
      // Without storage the prompt comes back on the next reload.
    }
  };

  return (
    <>
      {hidden ? null : (
        <div className="password-prompt">
          <Notice
            tone="warning"
            icon="key"
            title={t('password.title')}
            actions={
              <>
                <button type="button" className="button button-primary button-sm" onClick={() => setOpen(true)}>
                  {t('account.change')}
                </button>
                <button type="button" className="button button-link button-sm" onClick={later}>
                  {t('password.later')}
                </button>
              </>
            }
          >
            {t('password.message')}
          </Notice>
        </div>
      )}
      <AccountModal open={open} onClose={() => setOpen(false)} />
    </>
  );
}

export default PasswordPrompt;
