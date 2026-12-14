import { useRef, useState } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { AUTO_REFRESH_SECONDS } from '@dashboard/shared/autoRefresh';
import { ActionSheet, AppText, Icon } from '@/components/ui';
import { useAutoRefreshChoice, type AutoRefreshScreen } from '@/data/AutoRefreshContext';
import { CHROME_MAX_FONT_SCALE, MIN_TOUCH, spacing } from '@/theme/typography';

/** The auto-refresh choice of a screen, in its header: the rate on a button that opens None and 15 to 300 seconds. */
export function AutoRefreshButton({ screen }: { screen: AutoRefreshScreen }) {
  const { t } = useTranslation();
  const { seconds, choose } = useAutoRefreshChoice(screen);
  const [open, setOpen] = useState(false);
  const button = useRef<View>(null);
  const name = (s: number) => (s ? t('autoRefresh.every', { count: s }) : t('autoRefresh.none'));
  return (
    <>
      <Pressable
        ref={button}
        testID={'auto-refresh-' + screen}
        accessibilityRole="button"
        accessibilityLabel={t('autoRefresh.label') + ', ' + name(seconds)}
        accessibilityHint={t('autoRefresh.help')}
        onPress={() => setOpen(true)}
        hitSlop={4}
        style={({ pressed }) => [styles.base, { opacity: pressed ? 0.6 : 1 }]}
      >
        <Icon name={seconds ? 'refresh' : 'refresh-outline'} color={seconds ? 'primary' : 'textMuted'} size={20} />
        <AppText variant="caption" color={seconds ? 'primary' : 'textMuted'} maxFontSizeMultiplier={CHROME_MAX_FONT_SCALE} numberOfLines={1}>
          {seconds ? t('mobile.autoRefresh.short', { n: seconds }) : t('mobile.autoRefresh.off')}
        </AppText>
      </Pressable>
      <ActionSheet
        open={open}
        testID={'auto-refresh-' + screen + '-sheet'}
        title={t('autoRefresh.label')}
        closeLabel={t('common.close')}
        returnFocusRef={button}
        onClose={() => setOpen(false)}
        actions={AUTO_REFRESH_SECONDS.map((s) => ({
          key: String(s),
          label: name(s),
          icon: s === seconds ? 'checkmark' : undefined,
          onPress: () => choose(s),
        }))}
      />
    </>
  );
}

const styles = StyleSheet.create({
  base: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs, minHeight: MIN_TOUCH, paddingHorizontal: spacing.xs },
});
