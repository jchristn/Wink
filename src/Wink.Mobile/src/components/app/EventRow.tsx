import { Image, Pressable, StyleSheet, View, type AccessibilityActionEvent, type AccessibilityActionInfo } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { AppText, Icon } from '@/components/ui';
import { formatDateTime } from '@/i18n/format';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing, useLargeText } from '@/theme/typography';
import { EVENT_ICONS } from './badges';

/** One event in a list. `title` is the camera, or left out on the camera's own page. */
export function EventRow({ event, title, selected = false, onPress, accessibilityActions, onAccessibilityAction }: {
  event: CameraEvent;
  title?: string;
  selected?: boolean;
  onPress: () => void;
  /** More screen-reader actions (the swipe actions of the row). */
  accessibilityActions?: AccessibilityActionInfo[];
  onAccessibilityAction?: (event: AccessibilityActionEvent) => void;
}) {
  const { t, i18n } = useTranslation();
  const { colors } = useTheme();
  const client = useClient();
  const large = useLargeText();
  const look = EVENT_ICONS[event.EventType] ?? EVENT_ICONS.Motion;
  const type = t('mobile.eventType.' + event.EventType);
  const when = formatDateTime(event.StartUtc, i18n.language);
  const unread = !event.Acknowledged;
  return (
    <Pressable
      testID="event-row"
      accessibilityRole="button"
      accessibilityLabel={[title, type, event.Summary, when, unread ? t('mobile.events.unreviewed') : t('events.reviewed')].filter(Boolean).join(', ')}
      accessibilityState={{ selected }}
      accessibilityActions={accessibilityActions}
      onAccessibilityAction={onAccessibilityAction}
      onPress={onPress}
      style={({ pressed }) => [styles.row, large ? styles.stacked : null, { borderBottomColor: colors.border, backgroundColor: selected || pressed ? colors.background : colors.surface, borderLeftColor: selected ? colors.primary : 'transparent' }]}
    >
      <View style={[styles.thumb, { backgroundColor: event.SnapshotUrl ? colors.video : colors.background }]}>
        {event.SnapshotUrl ? <Image source={{ uri: client.mediaUrl(event.SnapshotUrl) }} style={StyleSheet.absoluteFill} resizeMode="cover" accessible={false} /> : <Icon name={look.icon} color={look.color} />}
      </View>
      <View style={large ? null : styles.text}>
        {title ? (
          <AppText variant="label" style={unread ? styles.unread : null} numberOfLines={large ? undefined : 1}>
            {title}
          </AppText>
        ) : null}
        <View style={styles.type}>
          <Icon name={look.icon} size={16} color={look.color} />
          <AppText variant="caption" color={look.color} style={styles.typeText}>
            {type}
          </AppText>
        </View>
        {event.Summary ? (
          <AppText variant="caption" muted numberOfLines={large ? undefined : 2}>
            {event.Summary}
          </AppText>
        ) : null}
        <AppText variant="caption" muted>
          {when}
        </AppText>
      </View>
      {unread ? <View style={[styles.dot, { backgroundColor: colors.primary }]} /> : null}
    </Pressable>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: spacing.md, paddingVertical: spacing.sm, paddingHorizontal: spacing.md, borderBottomWidth: StyleSheet.hairlineWidth, borderLeftWidth: 3, minHeight: 80 },
  stacked: { flexDirection: 'column', alignItems: 'flex-start' },
  thumb: { width: 112, height: 63, borderRadius: radius.sm, overflow: 'hidden', alignItems: 'center', justifyContent: 'center' },
  text: { flex: 1, gap: 2 },
  unread: { fontWeight: '700' },
  type: { flexDirection: 'row', alignItems: 'center', gap: spacing.xs },
  typeText: { fontWeight: '600', flexShrink: 1 },
  dot: { width: 10, height: 10, borderRadius: 5 },
});
