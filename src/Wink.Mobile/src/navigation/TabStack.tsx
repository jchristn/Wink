import { router, Stack } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { isInsecureUrl } from '@dashboard/shared/client';
import { useAuth } from '@/auth/AuthContext';
import { NotEncryptedBadge } from '@/components/app/NotEncrypted';
import { IconButton } from '@/components/ui/IconButton';
import { useTheme } from '@/theme/ThemeContext';
import { useLayout } from './useLayout';

/**
 * Where the header's back button of a screen leads when nothing in its tab is below it. `label` is a translation key.
 * With `replace`, the target is in the same tab and takes the screen's place; otherwise the app moves to it, as to
 * another tab.
 */
export interface BackTarget {
  href: '/' | '/events';
  label: string;
  replace?: boolean;
}

/** The stack of a tab. Titles are translation keys by route name; `back` adds a back button to the routes it names. */
export function TabStack({ titles, back = {} }: { titles: Record<string, string>; back?: Record<string, BackTarget> }) {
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
      {Object.entries(titles).map(([name, key], i) => {
        const target = back[name];
        return (
          <Stack.Screen
            key={name}
            name={name}
            options={({ navigation }) => ({
              title: t(key),
              headerRight: mark && i === 0 ? () => <NotEncryptedBadge compact /> : undefined,
              // A tablet has the sidebar, and a screen with another below it in the tab has the system back button.
              headerLeft:
                target && !(isTablet && !target.replace) && navigation.getState().index === 0
                  ? () => (
                      <IconButton
                        testID={'back-' + name.replace(/\W+/g, '-')}
                        icon="chevron-back"
                        label={t(target.label)}
                        onPress={() => (target.replace ? router.replace(target.href) : router.navigate(target.href))}
                      />
                    )
                  : undefined,
            })}
          />
        );
      })}
    </Stack>
  );
}
