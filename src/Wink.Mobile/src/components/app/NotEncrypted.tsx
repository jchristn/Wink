import { Alert, Pressable, StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { isInsecureUrl, isServerUrl } from '@dashboard/shared/client';
import { useAuth } from '@/auth/AuthContext';
import { AppText, Banner, Icon } from '@/components/ui';
import { MIN_TOUCH, spacing, touchSlop } from '@/theme/typography';

/** The warning where a server address is entered. Nothing for https. */
export function InsecureUrlWarning({ url }: { url: string }) {
  const { t } = useTranslation();
  if (!isServerUrl(url) || !isInsecureUrl(url)) return null;
  return <Banner compact testID="insecure-url-warning" tone="warning" title={t('mobile.insecure.title')} message={t('mobile.insecure.message')} />;
}

/** A small mark while signed in over plain http, which says why when pressed. */
export function NotEncryptedBadge({ compact = false }: { compact?: boolean }) {
  const { t } = useTranslation();
  const { serverUrl } = useAuth();
  if (!isInsecureUrl(serverUrl)) return null;
  return (
    <Pressable
      testID="not-encrypted"
      accessibilityRole="button"
      accessibilityLabel={t('mobile.insecure.badge')}
      onPress={() => Alert.alert(t('mobile.insecure.title'), t('mobile.insecure.message'))}
      hitSlop={compact ? 4 : touchSlop(24)}
      style={[styles.base, compact ? styles.compact : null]}
    >
      <Icon name="lock-open-outline" size={compact ? 22 : 16} color="warning" />
      {compact ? null : (
        <AppText variant="caption" color="warning">
          {t('mobile.insecure.badge')}
        </AppText>
      )}
    </Pressable>
  );
}

const styles = StyleSheet.create({
  base: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs, minHeight: 24 },
  compact: { minWidth: MIN_TOUCH, minHeight: MIN_TOUCH, justifyContent: 'center' },
});
