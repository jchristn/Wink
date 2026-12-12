import { Tabs } from 'expo-router/tabs';
import { StyleSheet, View, type ColorValue } from 'react-native';
import { useTranslation } from 'react-i18next';
import { Sidebar } from '@/components/app/Sidebar';
import { AppText, CountBadge, Icon } from '@/components/ui';
import { useHome } from '@/data/HomeContext';
import { NAV_ITEMS, type NavItem } from '@/navigation/navItems';
import { useLayout } from '@/navigation/useLayout';
import { needsSetup } from '@/screens/LiveScreen';
import { useTheme } from '@/theme/ThemeContext';
import { CHROME_MAX_FONT_SCALE } from '@/theme/typography';

export const unstable_settings = { initialRouteName: '(live)' };

function tabIcon(item: NavItem, badge: number) {
  return function TabIcon({ focused, size }: { focused: boolean; size: number }) {
    return (
      <View>
        <Icon name={focused ? item.activeIcon : item.icon} size={size} color={focused ? 'primary' : 'textMuted'} />
        {badge > 0 ? (
          <View style={styles.badge}>
            <CountBadge count={badge} />
          </View>
        ) : null}
      </View>
    );
  };
}

/** Labels grow with the text size up to a limit, where longer ones would be cut. */
function TabLabel({ focused, color, children }: { focused: boolean; color: ColorValue; children: string }) {
  return (
    <AppText variant="caption" maxFontSizeMultiplier={CHROME_MAX_FONT_SCALE} numberOfLines={1} adjustsFontSizeToFit minimumFontScale={0.7} style={[styles.label, { color }, focused ? styles.focused : null]}>
      {children}
    </AppText>
  );
}

/** Tabs on phones and a sidebar from 600 dp on. The tabs stay mounted when the window changes, so nothing is lost. */
export default function AppLayout() {
  const { isTablet } = useLayout();
  const { t } = useTranslation();
  const { colors } = useTheme();
  const { cameras, overview } = useHome();
  const badges: Partial<Record<NavItem['group'], number>> = { '(live)': cameras.filter(needsSetup).length, '(events)': overview?.EventsUnacknowledged ?? 0 };
  return (
    <Tabs
      tabBar={isTablet ? ({ state }) => <Sidebar active={state.routeNames[state.index]} badges={badges} /> : undefined}
      screenOptions={{
        headerShown: false,
        tabBarPosition: isTablet ? 'left' : 'bottom',
        tabBarActiveTintColor: colors.primary,
        tabBarInactiveTintColor: colors.textMuted,
        tabBarStyle: { backgroundColor: colors.surface, borderTopColor: colors.border },
        tabBarLabel: TabLabel,
        sceneStyle: { backgroundColor: colors.background },
      }}
    >
      {NAV_ITEMS.map((item) => {
        const badge = badges[item.group] ?? 0;
        return <Tabs.Screen key={item.group} name={item.group} options={{ title: t(item.label), tabBarButtonTestID: item.testID, tabBarAccessibilityLabel: badge ? `${t(item.label)}, ${badge}` : t(item.label), tabBarIcon: tabIcon(item, badge) }} />;
      })}
    </Tabs>
  );
}

const styles = StyleSheet.create({
  badge: { position: 'absolute', top: -6, right: -12 },
  label: { fontSize: 12, lineHeight: 16 },
  focused: { fontWeight: '600' },
});
