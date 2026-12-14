import { useRef } from 'react';
import { Pressable, StyleSheet, View } from 'react-native';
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
  onPress: () => void;
  testID?: string;
}

const ACTION_WIDTH = 84;

/**
 * A list row that shows its actions when swiped toward the start. Screen readers get the same actions from the row, as
 * they cannot swipe.
 */
export function SwipeRow({ actions, ...row }: ListRowProps & { actions: SwipeAction[] }) {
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
              style={({ pressed }) => [styles.action, { backgroundColor: action.danger ? colors.danger : colors.primary, opacity: pressed ? 0.8 : 1 }]}
            >
              <Icon name={action.icon} size={22} color="textInverse" />
              <AppText variant="caption" color="textInverse" numberOfLines={1} maxFontSizeMultiplier={1.3}>
                {action.label}
              </AppText>
            </Pressable>
          ))}
        </View>
      )}
    >
      <ListRow
        {...row}
        accessibilityActions={actions.map((a) => ({ name: a.name, label: a.label }))}
        onAccessibilityAction={(event) => {
          const action = actions.find((a) => a.name === event.nativeEvent.actionName);
          if (action) action.onPress();
        }}
      />
    </ReanimatedSwipeable>
  );
}

const styles = StyleSheet.create({
  actions: { flexDirection: 'row' },
  action: { flex: 1, minHeight: MIN_TOUCH, alignItems: 'center', justifyContent: 'center', gap: spacing.xs, paddingHorizontal: spacing.xs },
});
