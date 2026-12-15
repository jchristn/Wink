import Constants from 'expo-constants';
import { StyleSheet } from 'react-native';
import { useTranslation } from 'react-i18next';
import { AppText } from '@/components/ui';
import { spacing } from '@/theme/typography';

/** The app's version, small and centered, for the end of a screen. */
export function AppVersion() {
  const { t } = useTranslation();
  const version = Constants.expoConfig?.version;
  if (!version) return null;
  return (
    <AppText testID="app-version" variant="caption" muted accessibilityLabel={t('mobile.server.appVersion') + ', ' + version} style={styles.version}>
      {'Wink v' + version}
    </AppText>
  );
}

const styles = StyleSheet.create({
  version: { textAlign: 'center', paddingHorizontal: spacing.lg, paddingVertical: spacing.sm },
});
