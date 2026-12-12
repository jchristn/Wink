import { useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useAuth } from '@/auth/AuthContext';
import { AppText, Button, Icon, Screen } from '@/components/ui';
import { usePolling } from '@/data/usePolling';
import { spacing } from '@/theme/typography';

const RETRY_MS = 10000;

/** The saved session could not be checked because the server did not answer. It keeps trying. */
export function UnreachableScreen() {
  const { t } = useTranslation();
  const { retry, signOut, serverUrl } = useAuth();
  const [busy, setBusy] = useState(false);
  usePolling(() => void retry(), RETRY_MS);
  const again = async () => {
    setBusy(true);
    await retry();
    setBusy(false);
  };
  return (
    <Screen edges={['top', 'bottom', 'left', 'right']} testID="unreachable">
      <View style={styles.center}>
        <Icon name="cloud-offline-outline" size={48} color="warning" />
        <AppText variant="heading" accessibilityRole="header" style={styles.text}>
          {t('errors.network')}
        </AppText>
        <AppText muted style={styles.text}>
          {t('mobile.signIn.unreachable', { url: serverUrl })}
        </AppText>
        <Button testID="unreachable-retry" label={t('common.retry')} onPress={() => void again()} busy={busy} />
        <Button label={t('mobile.signIn.other')} variant="ghost" onPress={() => void signOut()} />
      </View>
    </Screen>
  );
}

const styles = StyleSheet.create({
  center: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: spacing.md, padding: spacing.xl },
  text: { textAlign: 'center' },
});
