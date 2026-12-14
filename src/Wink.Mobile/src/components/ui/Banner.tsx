import { StyleSheet, View } from 'react-native';
import { useTheme } from '../../theme/ThemeContext';
import { MIN_TOUCH, radius, spacing, useLargeText } from '../../theme/typography';
import { AppText } from './AppText';
import { Button } from './Button';
import { Icon } from './Icon';
import { IconButton } from './IconButton';

interface BannerProps {
  tone: 'warning' | 'info' | 'danger';
  title: string;
  message?: string;
  testID?: string;
  /** A non-blocking notice (a failed action) can be dismissed; the close button needs its translated label. */
  onDismiss?: () => void;
  dismissLabel?: string;
  actionLabel?: string;
  onAction?: () => void;
  /** A smaller notice, for one that stays on the screen. */
  compact?: boolean;
}

/** An inline notice. Warnings are announced to screen readers when they appear. */
export function Banner({ tone, title, message, testID, onDismiss, dismissLabel, actionLabel, onAction, compact }: BannerProps) {
  const { colors } = useTheme();
  // At large text sizes the words get the whole width: beside the icon and the close button they wrap one to a line.
  const large = useLargeText();
  const accent = tone === 'danger' ? colors.danger : tone === 'warning' ? colors.warning : colors.info;
  return (
    <View style={[styles.box, compact ? styles.compact : null, onAction ? styles.withAction : null, { borderColor: accent, backgroundColor: tone === 'info' ? colors.surface : colors.warningSurface }]}>
      <View style={styles.top}>
      <View
        testID={testID}
        accessible
        accessibilityLabel={[title, message].filter(Boolean).join(' ')}
        accessibilityRole={tone === 'info' ? 'text' : 'alert'}
        accessibilityLiveRegion={tone === 'info' ? 'none' : 'polite'}
        style={[styles.body, compact ? styles.bodyCompact : null, large ? styles.bodyStacked : null]}
      >
        <View style={large && onDismiss ? styles.iconRow : null}>
          <Icon size={compact ? 18 : undefined} name={tone === 'info' ? 'information-circle-outline' : 'warning-outline'} color={tone === 'danger' ? 'danger' : tone === 'warning' ? 'warning' : 'info'} />
        </View>
        <View style={large ? null : styles.text}>
          <AppText variant="label">{title}</AppText>
          {message ? <AppText variant="caption" muted>{message}</AppText> : null}
        </View>
      </View>
      {onDismiss ? (
        <View style={large ? styles.dismissCorner : null}>
          <IconButton icon="close" label={dismissLabel ?? 'Dismiss'} onPress={onDismiss} color="textMuted" testID={testID ? `${testID}-dismiss` : undefined} />
        </View>
      ) : null}
      </View>
      {actionLabel && onAction ? <Button label={actionLabel} onPress={onAction} variant="secondary" testID={testID ? `${testID}-action` : undefined} /> : null}
    </View>
  );
}

const styles = StyleSheet.create({
  box: { gap: spacing.sm, borderWidth: 1, borderLeftWidth: 4, borderRadius: radius.md, padding: spacing.md, marginHorizontal: spacing.md, marginBottom: spacing.lg },
  withAction: { paddingBottom: spacing.xs },
  compact: { paddingVertical: spacing.sm, paddingHorizontal: spacing.md, marginBottom: spacing.md },
  bodyCompact: { gap: spacing.sm, alignItems: 'center' },
  top: { flexDirection: 'row', alignItems: 'flex-start', gap: spacing.sm },
  body: { flex: 1, flexDirection: 'row', gap: spacing.md },
  text: { flex: 1, gap: 2 },
  bodyStacked: { flexDirection: 'column', gap: spacing.sm },
  iconRow: { minHeight: MIN_TOUCH, justifyContent: 'center' },
  dismissCorner: { position: 'absolute', top: 0, right: 0 },
});
