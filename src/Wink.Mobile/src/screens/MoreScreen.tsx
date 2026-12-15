import { router } from 'expo-router';
import { Linking } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useAuth } from '@/auth/AuthContext';
import { AppVersion } from '@/components/app/AppVersion';
import { DefaultPasswordBanner } from '@/components/app/DefaultPasswordBanner';
import { useSignOut } from '@/components/app/useSignOut';
import { ListRow, Screen, Section } from '@/components/ui';

export const GITHUB_URL = 'https://github.com/jchristn/Wink';
export const DISCORD_URL = 'https://discord.gg/tRAN8HgvK5';
export const PRIVACY_URL = GITHUB_URL + '/blob/main/PRIVACY.md';

const open = (url: string) => void Linking.openURL(url).catch(() => undefined);

/** The account, the server, preferences, and where to get help. */
export function MoreScreen() {
  const { t } = useTranslation();
  const { principal, serverUrl } = useAuth();
  const { signOut, dialog } = useSignOut();
  return (
    <Screen testID="more">
      <DefaultPasswordBanner />
      <Section title={t('mobile.more.home')}>
        <ListRow testID="more-account" icon="person-circle-outline" title={t('account.title')} subtitle={principal?.PrincipalName} onPress={() => router.push('/account')} />
        <ListRow testID="more-server" icon="server-outline" title={t('mobile.server.title')} subtitle={serverUrl} onPress={() => router.push('/server')} />
        <ListRow testID="more-alerts" icon="notifications-outline" title={t('mobile.alerts.title')} subtitle={t('mobile.alerts.summary')} onPress={() => router.push('/alerts')} />
        <ListRow testID="more-preferences" icon="options-outline" title={t('mobile.prefs.title')} subtitle={t('mobile.prefs.summary')} onPress={() => router.push('/preferences')} />
      </Section>
      <Section title={t('mobile.more.community')} footer={t('mobile.more.communityHelp')}>
        <ListRow testID="more-github" icon="logo-github" title="GitHub" subtitle={GITHUB_URL.replace('https://', '')} accessibilityHint={t('mobile.more.opensBrowser')} onPress={() => open(GITHUB_URL)} />
        <ListRow testID="more-discord" icon="logo-discord" title="Discord" subtitle={DISCORD_URL.replace('https://', '')} accessibilityHint={t('mobile.more.opensBrowser')} onPress={() => open(DISCORD_URL)} />
        <ListRow testID="more-privacy" icon="shield-checkmark-outline" title={t('mobile.more.privacy')} accessibilityHint={t('mobile.more.opensBrowser')} onPress={() => open(PRIVACY_URL)} />
      </Section>
      <Section>
        <ListRow testID="sign-out" icon="log-out-outline" title={t('topbar.logout')} destructive onPress={signOut} />
      </Section>
      <AppVersion />
      {dialog}
    </Screen>
  );
}
