import { Stack } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { isInsecureUrl } from '@dashboard/shared/client';
import { useAuth } from '@/auth/AuthContext';
import { NotEncryptedBadge } from '@/components/app/NotEncrypted';
import { useTheme } from '@/theme/ThemeContext';
import { useLayout } from './useLayout';

/** The stack of a tab. Titles are translation keys by route name. */
export function TabStack({ titles }: { titles: Record<string, string> }) {
  const { colors } = useTheme();
  const { isTablet } = useLayout();
  const { t } = useTranslation();
  const { serverUrl } = useAuth();
  const mark = !isTablet && isInsecureUrl(serverUrl);
  return (
    <Stack
      screenOptions={{
        headerStyle: { backgroundColor: colors.surface },
        headerTintColor: colors.primary,
        headerTitleStyle: { color: colors.text },
        headerBackButtonDisplayMode: 'minimal',
        contentStyle: { backgroundColor: colors.background },
      }}
    >
      {Object.entries(titles).map(([name, key], i) => (
        <Stack.Screen key={name} name={name} options={{ title: t(key), headerRight: mark && i === 0 ? () => <NotEncryptedBadge compact /> : undefined }} />
      ))}
    </Stack>
  );
}
