import { useEffect, useState } from 'react';
import { ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useAuth, useClient } from '@/auth/AuthContext';
import { Button, Chip, Label } from '@/components/ui';
import { changeLocale, LOCALE_NAMES, type LocaleCode } from '@/i18n';
import { useColors } from '@/theme';

/** Who is signed in, the language, and signing out. */
export default function SettingsScreen() {
  const { t, i18n } = useTranslation();
  const c = useColors();
  const { principal, serverUrl, signOut } = useAuth();
  const client = useClient();
  const [version, setVersion] = useState<string | null>(null);
  useEffect(() => {
    let active = true;
    client.getHealth().then(
      (health) => active && setVersion(health.Version),
      () => undefined
    );
    return () => {
      active = false;
    };
  }, [client]);
  const rows = [
    [t('server.principal'), principal?.PrincipalName],
    [t('topbar.tenant'), principal?.TenantName],
    [t('login.serverUrl'), serverUrl],
    [t('server.version'), version],
  ];
  return (
    <ScrollView contentContainerStyle={styles.page}>
      <View style={[styles.card, { backgroundColor: c.surface, borderColor: c.border }]}>
        {rows.map(([label, value]) => (
          <View key={label}>
            <Label size={14} tone="muted">
              {label}
            </Label>
            <Label selectable>{value || t('common.unknown')}</Label>
          </View>
        ))}
      </View>
      <Label bold accessibilityRole="header">
        {t('common.language')}
      </Label>
      <View style={styles.languages}>
        {(Object.entries(LOCALE_NAMES) as [LocaleCode, string][]).map(([code, name]) => (
          <Chip key={code} title={name} selected={i18n.language === code} onPress={() => changeLocale(code)} />
        ))}
      </View>
      <Button kind="danger" title={t('topbar.logout')} onPress={signOut} testID="sign-out" />
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  page: { padding: 16, gap: 16 },
  card: { padding: 16, gap: 12, borderWidth: 1, borderRadius: 10 },
  languages: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
});
