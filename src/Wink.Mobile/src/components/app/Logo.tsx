import { Image } from 'react-native';
import { useTheme } from '@/theme/ThemeContext';

const LOGO = { light: require('../../../assets/images/logo-light.png'), dark: require('../../../assets/images/logo-dark.png') };
const GLYPH = { light: require('../../../assets/images/glyph-light.png'), dark: require('../../../assets/images/glyph-dark.png') };
const LOGO_RATIO = 900 / 199;

/** The Wink logo for the theme in use. */
export function Logo({ height }: { height: number }) {
  const { dark } = useTheme();
  return <Image source={dark ? LOGO.dark : LOGO.light} style={{ height, width: height * LOGO_RATIO }} resizeMode="contain" accessibilityRole="image" accessibilityLabel="Wink" accessibilityIgnoresInvertColors />;
}

/** The glyph alone, for small places. Decorative. */
export function Glyph({ size }: { size: number }) {
  const { dark } = useTheme();
  return <Image source={dark ? GLYPH.dark : GLYPH.light} style={{ height: size, width: size }} accessible={false} accessibilityIgnoresInvertColors />;
}
