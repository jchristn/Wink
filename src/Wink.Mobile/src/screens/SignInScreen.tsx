import { useRef, useState } from 'react';
import { Linking, StyleSheet, View, type TextInput } from 'react-native';
import { useTranslation } from 'react-i18next';
import { ApiError, isServerUrl } from '@dashboard/shared/client';
import { useAuth } from '@/auth/AuthContext';
import { usePasswordForm } from '@/auth/LockContext';
import { LocalePicker } from '@/components/app/LocalePicker';
import { Logo } from '@/components/app/Logo';
import { InsecureUrlWarning } from '@/components/app/NotEncrypted';
import { AppText, Banner, Button, Icon, IconButton, Screen, Section, TextField } from '@/components/ui';
import { spacing } from '@/theme/typography';
import { DISCORD_URL, GITHUB_URL } from './MoreScreen';

/** The account that a new server starts with. */
export const FIRST_SIGN_IN = { email: 'admin@wink', password: 'password' };

function errorKey(err: unknown): string {
  if (!(err instanceof ApiError)) return 'login.errors.unexpected';
  if (err.network) return 'mobile.signIn.unreachable';
  if (err.status === 401) return 'login.errors.rejected';
  if (err.status === 404 || err.status === 405) return 'login.errors.notWink';
  if (err.status === 429) return 'login.errors.rateLimited';
  return 'login.errors.unexpected';
}

/** The port of the web dashboard, which passes the app's requests on to the server. */
const DEFAULT_PORT = 8801;

/** Add what a person leaves out: 192.168.1.10 becomes http://192.168.1.10:8801. An address with http or https stays as it is. */
export function completeUrl(value: string): string {
  const text = value.trim().replace(/\/+$/, '');
  if (!text || /^[a-z]+:\/\//i.test(text)) return text;
  return 'http://' + text + (/:\d+$/.test(text) ? '' : ':' + DEFAULT_PORT);
}

/** Server address, email, and password. */
export function SignInScreen() {
  usePasswordForm();
  const { t } = useTranslation();
  const { signIn, serverUrl, email: lastEmail, notice } = useAuth();
  const [url, setUrl] = useState(serverUrl);
  const [email, setEmail] = useState(lastEmail);
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const emailField = useRef<TextInput>(null);
  const passwordField = useRef<TextInput>(null);

  const submit = async () => {
    const address = completeUrl(url);
    setUrl(address);
    if (!isServerUrl(address)) return setError('mobile.signIn.badUrl');
    if (!email.trim() || !password) return setError('login.errors.required');
    setBusy(true);
    setError(null);
    try {
      await signIn(address, email.trim(), password);
    } catch (err) {
      setError(errorKey(err));
      setBusy(false);
    }
  };

  return (
    <Screen edges={['top', 'bottom', 'left', 'right']} maxWidth={480} testID="sign-in">
      <View style={styles.header}>
        <Logo height={44} />
        <AppText muted style={styles.center}>
          {t('login.tagline')}
        </AppText>
      </View>
      {notice && !error ? <Banner testID="sign-in-notice" tone="warning" title={t(notice, { url: serverUrl })} /> : null}
      <View style={styles.form}>
        <TextField
          testID="server-url"
          label={t('mobile.signIn.server')}
          hint={t('mobile.signIn.serverHelp')}
          value={url}
          onChangeText={setUrl}
          onBlur={() => setUrl(completeUrl)}
          placeholder="http://192.168.1.10:8801"
          autoCapitalize="none"
          autoCorrect={false}
          keyboardType="url"
          textContentType="URL"
          editable={!busy}
          returnKeyType="next"
          onSubmitEditing={() => emailField.current?.focus()}
        />
      </View>
      <InsecureUrlWarning url={url} />
      <View style={styles.form}>
        <TextField
          ref={emailField}
          testID="sign-in-email"
          label={t('login.email')}
          value={email}
          onChangeText={setEmail}
          placeholder={FIRST_SIGN_IN.email}
          autoCapitalize="none"
          autoCorrect={false}
          autoComplete="email"
          textContentType="username"
          keyboardType="email-address"
          editable={!busy}
          returnKeyType="next"
          onSubmitEditing={() => passwordField.current?.focus()}
        />
        <TextField
          ref={passwordField}
          testID="sign-in-password"
          label={t('login.password')}
          value={password}
          onChangeText={setPassword}
          secret
          revealLabel={t('login.show')}
          hideLabel={t('login.hide')}
          autoComplete="current-password"
          textContentType="password"
          editable={!busy}
          returnKeyType="go"
          onSubmitEditing={() => void submit()}
        />
        {error ? (
          <View accessibilityRole="alert" accessibilityLiveRegion="assertive" style={styles.error} testID="sign-in-error">
            <Icon name="alert-circle" color="danger" />
            <AppText color="danger" style={styles.fill}>
              {t(error, { url: completeUrl(url) })}
            </AppText>
          </View>
        ) : null}
        <Button testID="sign-in-submit" label={t(busy ? 'login.connecting' : 'login.connect')} onPress={() => void submit()} busy={busy} />
        <AppText variant="caption" muted style={styles.first}>
          {t('mobile.signIn.firstTime', FIRST_SIGN_IN)}
        </AppText>
      </View>
      <Section>
        <LocalePicker />
      </Section>
      <View style={styles.links}>
        <IconButton icon="logo-github" label="GitHub" color="textMuted" onPress={() => void Linking.openURL(GITHUB_URL).catch(() => undefined)} />
        <IconButton icon="logo-discord" label="Discord" color="textMuted" onPress={() => void Linking.openURL(DISCORD_URL).catch(() => undefined)} />
      </View>
    </Screen>
  );
}

const styles = StyleSheet.create({
  fill: { flex: 1 },
  header: { alignItems: 'center', gap: spacing.lg, paddingTop: spacing.xxl + spacing.lg, marginBottom: spacing.xxl, paddingHorizontal: spacing.lg },
  center: { textAlign: 'center' },
  first: { textAlign: 'center', marginVertical: spacing.sm },
  form: { paddingHorizontal: spacing.lg, marginBottom: spacing.sm },
  error: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, marginBottom: spacing.md },
  links: { flexDirection: 'row', justifyContent: 'center', gap: spacing.md },
});
