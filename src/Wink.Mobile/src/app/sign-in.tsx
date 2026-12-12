import { useState } from 'react';
import { Image, KeyboardAvoidingView, Platform, ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { SafeAreaView } from 'react-native-safe-area-context';
import { ApiError, isInsecureUrl, isServerUrl } from '@dashboard/shared/client';
import { useAuth } from '@/auth/AuthContext';
import { Button, Field, Label } from '@/components/ui';
import { useColors } from '@/theme';

function errorKey(err: unknown): string {
  if (!(err instanceof ApiError)) return 'login.errors.unexpected';
  if (err.network) return 'login.errors.unreachable';
  if (err.status === 401) return 'login.errors.rejected';
  if (err.status === 404) return 'login.errors.notWink';
  if (err.status === 429) return 'login.errors.rateLimited';
  return 'login.errors.unexpected';
}

/** Server address, email, and password. */
export default function SignInScreen() {
  const { t } = useTranslation();
  const c = useColors();
  const { signIn, serverUrl, notice, retry } = useAuth();
  const [url, setUrl] = useState(serverUrl);
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const submit = async () => {
    if (!isServerUrl(url)) return setError('login.errors.badUrl');
    if (!email.trim() || !password) return setError('login.errors.required');
    setBusy(true);
    setError(null);
    try {
      await signIn(url, { email: email.trim(), password });
    } catch (err) {
      setError(errorKey(err));
      setBusy(false);
    }
  };

  return (
    <SafeAreaView style={[styles.fill, { backgroundColor: c.bg }]}>
      <KeyboardAvoidingView style={styles.fill} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        <ScrollView contentContainerStyle={styles.page} keyboardShouldPersistTaps="handled">
          <View style={styles.form}>
            { }
            <Image source={require('../../assets/images/splash-icon.png')} style={styles.logo} accessibilityIgnoresInvertColors accessible={false} />
            <Label size={24} bold accessibilityRole="header">
              {t('login.title')}
            </Label>
            <Label tone="muted">{t('login.tagline')}</Label>
            {notice ? (
              <View style={styles.notice}>
                <Label tone="warning">{t(notice, { url: serverUrl })}</Label>
                {notice === 'login.errors.restoreUnreachable' ? <Button kind="plain" title={t('common.retry')} onPress={retry} /> : null}
              </View>
            ) : null}
            <Field label={t('login.serverUrl')} value={url} onChangeText={setUrl} placeholder="http://192.168.1.10:8800" autoCapitalize="none" autoCorrect={false} keyboardType="url" editable={!busy} testID="server-url" />
            {isServerUrl(url) && isInsecureUrl(url) ? (
              <Label size={14} tone="warning" testID="insecure-url-warning">
                {t('login.insecure')}
              </Label>
            ) : null}
            <Field label={t('login.email')} value={email} onChangeText={setEmail} autoCapitalize="none" autoCorrect={false} autoComplete="email" textContentType="username" keyboardType="email-address" editable={!busy} testID="sign-in-email" />
            <Field label={t('login.password')} value={password} onChangeText={setPassword} secureTextEntry autoComplete="current-password" textContentType="password" editable={!busy} onSubmitEditing={submit} testID="sign-in-password" />
            {error ? (
              <Label tone="danger" accessibilityRole="alert">
                {t(error, { url })}
              </Label>
            ) : null}
            <Button title={busy ? t('login.connecting') : t('login.connect')} onPress={submit} disabled={busy} />
          </View>
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  fill: { flex: 1 },
  page: { flexGrow: 1, justifyContent: 'center', padding: 24 },
  form: { width: '100%', maxWidth: 440, alignSelf: 'center', gap: 16 },
  logo: { width: 72, height: 72 },
  notice: { gap: 8 },
});
