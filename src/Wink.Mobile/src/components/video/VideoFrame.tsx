import type { ReactNode } from 'react';
import { ActivityIndicator, StyleSheet, View } from 'react-native';
import { AppText, Icon, type IconName } from '@/components/ui';
import { useTheme } from '@/theme/ThemeContext';
import { spacing } from '@/theme/typography';

/** The 16:9 black box that every video sits in. */
export function VideoFrame({ children, testID }: { children: ReactNode; testID?: string }) {
  const { colors } = useTheme();
  return (
    <View testID={testID} style={[styles.frame, { backgroundColor: colors.video }]}>
      {children}
    </View>
  );
}

/** A message or spinner over the video. */
export function VideoMessage({ text, icon, busy = false, children }: { text?: string; icon?: IconName; busy?: boolean; children?: ReactNode }) {
  const { colors } = useTheme();
  return (
    <View style={styles.over} pointerEvents="box-none" accessibilityLiveRegion="polite">
      {busy ? <ActivityIndicator color={colors.videoText} /> : icon ? <Icon name={icon} size={28} color="videoText" /> : null}
      {text ? (
        <AppText variant="caption" color="videoText" style={styles.text}>
          {text}
        </AppText>
      ) : null}
      {children}
    </View>
  );
}

const styles = StyleSheet.create({
  frame: { width: '100%', aspectRatio: 16 / 9, overflow: 'hidden' },
  over: { ...StyleSheet.absoluteFill, alignItems: 'center', justifyContent: 'center', gap: spacing.sm, padding: spacing.lg },
  text: { textAlign: 'center' },
});
