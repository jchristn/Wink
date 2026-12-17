import { useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { ApiError } from '@dashboard/shared/client';
import { useAuth } from '@/auth/AuthContext';
import { usePasswordForm } from '@/auth/LockContext';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { Banner, Button, FormActions, KeyValueRow, Screen, Section, TextField } from '@/components/ui';
import { useAction } from '@/data/useAction';
import { formatDateTime } from '@/i18n/format';
import { spacing } from '@/theme/typography';

const MIN_LENGTH = 8;

/** Who is signed in, and a new password. */
export function AccountScreen() {
  usePasswordForm();
  const { t, i18n } = useTranslation();
  const { principal, changePassword } = useAuth();
  const { busy, error, run, clear } = useAction();
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [repeat, setRepeat] = useState('');
  const [problem, setProblem] = useState<{ field: 'current' | 'next' | 'repeat'; key: string } | null>(null);
  const [done, setDone] = useState(false);

  const save = async () => {
    setDone(false);
    if (next.length < MIN_LENGTH) return setProblem({ field: 'next', key: 'account.tooShort' });
    if (next === current) return setProblem({ field: 'next', key: 'mobile.account.same' });
    if (next !== repeat) return setProblem({ field: 'repeat', key: 'account.mismatch' });
    setProblem(null);
    if (!(await run(() => changePassword(current, next)))) return;
    setCurrent('');
    setNext('');
    setRepeat('');
    setDone(true);
  };
  const errorOf = (field: 'current' | 'next' | 'repeat') => (problem?.field === field ? t(problem.key) : null);
  const wrong = error instanceof ApiError && (error.status === 401 || error.status === 403);
  const secret = { secret: true, revealLabel: t('login.show'), hideLabel: t('login.hide'), editable: !busy };

  return (
    <Screen
      testID="account"
      footer={
        <FormActions>
          <Button testID="password-save" label={t('account.change')} onPress={() => void save()} busy={busy} disabled={!current || !next || !repeat} />
        </FormActions>
      }
    >
      {principal?.PasswordIsDefault ? <Banner tone="warning" title={t('mobile.defaultPassword.title')} message={t('mobile.defaultPassword.message')} /> : null}
      {done ? <Banner testID="password-changed" tone="info" title={t('mobile.account.changed')} onDismiss={() => setDone(false)} dismissLabel={t('common.dismiss')} /> : null}
      {wrong ? null : <ErrorBanner error={error} onDismiss={clear} />}
      <Section title={t('mobile.account.signedIn')}>
        <KeyValueRow label={t('login.email')} value={principal?.PrincipalName} />
        {principal?.ExpiresUtc ? <KeyValueRow label={t('mobile.account.until')} value={formatDateTime(principal.ExpiresUtc, i18n.language)} /> : null}
      </Section>
      <Section title={t('account.change')} footer={t('mobile.account.help')}>
        <View style={styles.form}>
          <TextField testID="password-current" label={t('account.current')} value={current} onChangeText={setCurrent} error={wrong ? t('mobile.account.wrong') : null} textContentType="password" autoComplete="current-password" {...secret} />
          <TextField testID="password-new" label={t('account.next')} value={next} onChangeText={setNext} error={errorOf('next')} hint={t('account.tooShort')} textContentType="newPassword" autoComplete="new-password" {...secret} />
          <TextField testID="password-repeat" label={t('account.repeat')} value={repeat} onChangeText={setRepeat} error={errorOf('repeat')} textContentType="newPassword" autoComplete="new-password" {...secret} />
        </View>
      </Section>
    </Screen>
  );
}

const styles = StyleSheet.create({ form: { padding: spacing.lg, paddingBottom: 0 } });
