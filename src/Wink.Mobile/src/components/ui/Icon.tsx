import Ionicons from '@expo/vector-icons/Ionicons';
import type { ComponentProps } from 'react';
import { I18nManager } from 'react-native';
import { useTheme } from '../../theme/ThemeContext';
import type { Palette } from '../../theme/palette';

export type IconName = ComponentProps<typeof Ionicons>['name'];

export interface IconProps {
  name: IconName;
  size?: number;
  color?: keyof Palette;
  /** Decorative by default; pass a label only when the icon alone carries meaning. */
  accessibilityLabel?: string;
}

/** Arrows that point along the reading direction. They turn around in a right-to-left layout. */
const DIRECTIONAL = /^(chevron|arrow)-(forward|back)|^log-out/;

export function Icon({ name, size = 22, color = 'text', accessibilityLabel }: IconProps) {
  const { colors } = useTheme();
  return (
    <Ionicons
      name={name}
      size={size}
      color={colors[color]}
      style={I18nManager.isRTL && DIRECTIONAL.test(String(name)) ? { transform: [{ scaleX: -1 }] } : undefined}
      accessible={!!accessibilityLabel}
      accessibilityLabel={accessibilityLabel}
      importantForAccessibility={accessibilityLabel ? 'yes' : 'no-hide-descendants'}
    />
  );
}
