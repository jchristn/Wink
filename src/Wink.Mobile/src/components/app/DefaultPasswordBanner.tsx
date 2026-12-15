import { router } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { useAuth } from '@/auth/AuthContext';
import { Banner } from '@/components/ui';

/** Asks for a new password while the account still has its first one. Closing it lasts until the next sign-in. */
export function DefaultPasswordBanner() {
  const { principal, passwordPromptClosed, closePasswordPrompt } = useAuth();
  const { t } = useTranslation();
  if (!principal?.PasswordIsDefault || passwordPromptClosed) return null;
  return (
    <Banner
      testID="default-password"
      tone="warning"
      title={t('mobile.defaultPassword.title')}
      message={t('mobile.defaultPassword.message')}
      actionLabel={t('account.change')}
      onAction={() => router.push('/account', { withAnchor: true })}
      onDismiss={closePasswordPrompt}
      dismissLabel={t('common.dismiss')}
    />
  );
}
