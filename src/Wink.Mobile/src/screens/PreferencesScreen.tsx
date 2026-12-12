import { Platform, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useLock } from '@/auth/LockContext';
import { LocalePicker } from '@/components/app/LocalePicker';
import { ThemePicker } from '@/components/app/ThemePicker';
import { Screen, Section, SwitchRow } from '@/components/ui';
import { spacing } from '@/theme/typography';

/** Appearance, language, and the app lock. All of it is kept on this device only. */
export function PreferencesScreen() {
  const { t } = useTranslation();
  const { enabled, available, setEnabled } = useLock();
  return (
    <Screen testID="preferences">
      <Section title={t('appearance.title')} footer={t('mobile.prefs.systemHelp')}>
        <View style={styles.theme}>
          <ThemePicker />
        </View>
      </Section>
      <Section title={t('common.language')}>
        <LocalePicker />
      </Section>
      <Section title={t('mobile.lock.section')} footer={available ? undefined : t('mobile.lock.unavailable')}>
        <View style={styles.lock}>
          <SwitchRow testID="app-lock" label={t(Platform.OS === 'ios' ? 'mobile.lock.labelIos' : 'mobile.lock.label')} hint={t('mobile.lock.help')} value={enabled} disabled={!available} onChange={(on) => void setEnabled(on)} />
        </View>
      </Section>
    </Screen>
  );
}

const styles = StyleSheet.create({
  theme: { padding: spacing.md },
  lock: { paddingHorizontal: spacing.lg, paddingTop: spacing.md },
});
