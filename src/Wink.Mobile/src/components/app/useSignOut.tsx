import { useTranslation } from 'react-i18next';
import { useAuth } from '@/auth/AuthContext';
import { useConfirm } from './useConfirm';

/** Sign-out with a confirmation, for every sign-out button. Render `dialog` once. */
export function useSignOut() {
  const { t } = useTranslation();
  const { signOut } = useAuth();
  const [dialog, ask] = useConfirm();
  const start = () => ask({ title: t('mobile.signOut.title'), message: t('mobile.signOut.message'), confirmLabel: t('topbar.logout'), onConfirm: () => void signOut() });
  return { signOut: start, dialog };
}
