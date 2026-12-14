import { useRef, type ReactNode } from 'react';
import { Pressable, StyleSheet, View, type AccessibilityActionEvent, type AccessibilityActionInfo } from 'react-native';
import ReanimatedSwipeable, { type SwipeableMethods } from 'react-native-gesture-handler/ReanimatedSwipeable';
import { useTheme } from '@/theme/ThemeContext';
import { MIN_TOUCH, spacing } from '@/theme/typography';
import { AppText } from './AppText';
import { Icon, type IconName } from './Icon';
import { ListRow, type ListRowProps } from './ListRow';

/** One button shown when a row is swiped. */
export interface SwipeAction {
  /** Name for screen readers and the action list; unique within the row. */
  name: string;
  label: string;
  icon: IconName;
  danger?: boolean;
  /** Background of the button when it is not dangerous; the primary colour by default. */
  color?: 'primary' | 'info' | 'success' | 'warning';
  onPress: () => void;
  testID?: string;
}

const ACTION_WIDTH = 84;

/** The swipe actions as screen-reader actions, for the row inside SwipeActions. */
export function swipeAccessibility(actions: SwipeAction[]): { accessibilityActions: AccessibilityActionInfo[]; onAccessibilityAction: (event: AccessibilityActionEvent) => void } {
  return {
    accessibilityActions: actions.map((a) => ({ name: a.name, label: a.label })),
    onAccessibilityAction: (event) => actions.find((a) => a.name === event.nativeEvent.actionName)?.onPress(),
  };
}

/**
 * Any row that shows actions when swiped toward the start. The row should offer the same actions to screen readers,
 * which cannot swipe: see swipeAccessibility.
 */
export function SwipeActions({ actions, children }: { actions: SwipeAction[]; children: ReactNode }) {
  const { colors } = useTheme();
  const swipeable = useRef<SwipeableMethods>(null);
  const run = (action: SwipeAction) => {
    swipeable.current?.close();
    action.onPress();
  };

  return (
    <ReanimatedSwipeable
      ref={swipeable}
      friction={1.5}
      rightThreshold={ACTION_WIDTH / 2}
      overshootRight={false}
      renderRightActions={() => (
        <View style={[styles.actions, { width: ACTION_WIDTH * actions.length }]}>
          {actions.map((action) => (
            <Pressable
              key={action.name}
              testID={action.testID}
              accessibilityRole="button"
              accessibilityLabel={action.label}
              onPress={() => run(action)}
              style={({ pressed }) => [styles.action, { backgroundColor: action.danger ? colors.danger : action.color ? colors[action.color] : colors.primary, opacity: pressed ? 0.8 : 1 }]}
            >
              <Icon name={action.icon} size={22} color="textInverse" />
              <AppText variant="caption" color="textInverse" numberOfLines={2} maxFontSizeMultiplier={1.3} style={styles.label}>
                {action.label}
              </AppText>
            </Pressable>
          ))}
        </View>
      )}
    >
      {children}
    </ReanimatedSwipeable>
  );
}

/** A list row that shows its actions when swiped toward the start, and offers them to screen readers. */
export function SwipeRow({ actions, ...row }: ListRowProps & { actions: SwipeAction[] }) {
  return (
    <SwipeActions actions={actions}>
      <ListRow {...row} {...swipeAccessibility(actions)} />
    </SwipeActions>
  );
}

const styles = StyleSheet.create({
  actions: { flexDirection: 'row' },
  label: { textAlign: 'center' },
  action: { flex: 1, minHeight: MIN_TOUCH, alignItems: 'center', justifyContent: 'center', gap: spacing.xs, paddingHorizontal: spacing.xs },
});
