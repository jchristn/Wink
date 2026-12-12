import { router } from 'expo-router';
import { Platform, Pressable, ScrollView, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useAuth } from '@/auth/AuthContext';
import { AppText, CountBadge, Icon } from '@/components/ui';
import { NAV_ITEMS, type NavItem } from '@/navigation/navItems';
import { RAIL_WIDTH, SIDEBAR_WIDTH, navModeFor, useLayout, useSidebarPreference } from '@/navigation/useLayout';
import { useTheme } from '@/theme/ThemeContext';
import { CHROME_MAX_FONT_SCALE, MIN_TOUCH, radius, spacing } from '@/theme/typography';
import { Glyph, Logo } from './Logo';
import { NotEncryptedBadge } from './NotEncrypted';
import { useSignOut } from './useSignOut';

/**
 * Tablet navigation in place of the tab bar, on windows at least 600 dp wide. Medium windows get a rail of icons, so the
 * video keeps its width. The button at the top changes between the two, and the choice is kept.
 */
export function Sidebar({ active, badges }: { active: string; badges: Partial<Record<NavItem['group'], number>> }) {
  const { colors } = useTheme();
  const { navMode, width } = useLayout();
  const { setPreference } = useSidebarPreference();
  const { t } = useTranslation();
  const insets = useSafeAreaInsets();
  const { serverUrl } = useAuth();
  const { signOut, dialog } = useSignOut();
  const rail = navMode === 'rail';
  const toggle = () => {
    const target = rail ? 'sidebar' : 'rail';
    setPreference(navModeFor(width, 'auto') === target ? 'auto' : target === 'sidebar' ? 'expanded' : 'collapsed');
  };

  return (
    <View testID="sidebar" style={[styles.wrap, { width: (rail ? RAIL_WIDTH : SIDEBAR_WIDTH) + insets.left, paddingLeft: insets.left, paddingTop: insets.top, backgroundColor: colors.surface, borderRightColor: colors.border }]}>
      <View style={rail ? styles.railBrand : styles.brand}>
        {rail ? (
          <Glyph size={44} />
        ) : (
          <View style={styles.fill}>
            <Logo height={26} />
            <AppText variant="caption" muted numberOfLines={1}>
              {serverUrl.replace(/^https?:\/\//, '')}
            </AppText>
            <NotEncryptedBadge />
          </View>
        )}
        <Pressable testID="sidebar-toggle" accessibilityRole="button" accessibilityLabel={t(rail ? 'mobile.nav.expand' : 'mobile.nav.collapse')} accessibilityState={{ expanded: !rail }} onPress={toggle} style={styles.toggle}>
          <Icon name={rail ? 'chevron-forward' : 'chevron-back'} size={18} color="textMuted" />
        </Pressable>
      </View>
      {rail ? (
        <View style={styles.center}>
          <NotEncryptedBadge compact />
        </View>
      ) : null}
      <ScrollView contentContainerStyle={{ paddingBottom: insets.bottom + spacing.lg }}>
        {NAV_ITEMS.map((item) => {
          const selected = item.group === active;
          const badge = badges[item.group] ?? 0;
          return (
            <Pressable
              key={item.group}
              testID={item.testID}
              accessibilityRole="link"
              accessibilityLabel={badge ? `${t(item.label)}, ${badge}` : t(item.label)}
              accessibilityState={{ selected }}
              onPress={() => router.navigate(item.path)}
              style={({ pressed }) => [rail ? styles.railItem : styles.item, { borderLeftColor: selected ? colors.primary : 'transparent', backgroundColor: selected || pressed ? colors.background : 'transparent' }]}
            >
              <Icon name={selected ? item.activeIcon : item.icon} size={22} color={selected ? 'primary' : 'textMuted'} />
              {rail ? (
                badge ? (
                  <View style={styles.railBadge} pointerEvents="none">
                    <CountBadge count={badge} />
                  </View>
                ) : null
              ) : (
                <>
                  <AppText variant="label" numberOfLines={1} maxFontSizeMultiplier={CHROME_MAX_FONT_SCALE} style={styles.fill} color={selected ? 'primary' : 'text'}>
                    {t(item.label)}
                  </AppText>
                  <CountBadge count={badge} />
                </>
              )}
            </Pressable>
          );
        })}
        <View style={[styles.divider, { backgroundColor: colors.border }]} />
        <Pressable accessibilityRole="button" accessibilityLabel={t('topbar.logout')} onPress={signOut} style={[rail ? styles.railItem : styles.item, styles.unselected]}>
          <Icon name="log-out-outline" size={22} color="danger" />
          {rail ? null : (
            <AppText variant="label" color="danger" style={styles.fill} maxFontSizeMultiplier={CHROME_MAX_FONT_SCALE}>
              {t('topbar.logout')}
            </AppText>
          )}
        </Pressable>
      </ScrollView>
      {dialog}
    </View>
  );
}

const ROW = Platform.OS === 'ios' ? 48 : MIN_TOUCH + 4;

const styles = StyleSheet.create({
  wrap: { borderRightWidth: StyleSheet.hairlineWidth, height: '100%' },
  fill: { flex: 1 },
  center: { alignItems: 'center' },
  brand: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, paddingLeft: spacing.lg, paddingRight: spacing.xs, paddingVertical: spacing.md },
  railBrand: { alignItems: 'center', gap: spacing.xs, paddingVertical: spacing.sm },
  toggle: { width: MIN_TOUCH, height: MIN_TOUCH, alignItems: 'center', justifyContent: 'center', borderRadius: radius.sm },
  item: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, minHeight: ROW, paddingHorizontal: spacing.md, borderLeftWidth: 3 },
  railItem: { alignItems: 'center', justifyContent: 'center', minHeight: MIN_TOUCH + 6, borderLeftWidth: 3, borderLeftColor: 'transparent' },
  unselected: { borderLeftColor: 'transparent' },
  railBadge: { position: 'absolute', top: 4, right: 10 },
  divider: { height: StyleSheet.hairlineWidth, margin: spacing.md },
});
