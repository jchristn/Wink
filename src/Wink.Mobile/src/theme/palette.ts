/** Color tokens for one theme. Every component reads colors from here, never literals. */
export interface Palette {
  background: string;
  surface: string;
  surfaceRaised: string;
  /** Hairlines between rows and around cards (decorative; not relied on to find a control). */
  border: string;
  /** Boundary of a form control: at least 3:1 against the surfaces it sits on, unlike the decorative `border`. */
  control: string;
  /** Empty part of a bar, such as the hours without video on the timeline: at least 3:1 against what fills it. */
  track: string;
  text: string;
  textMuted: string;
  textInverse: string;
  primary: string;
  primaryText: string;
  danger: string;
  dangerText: string;
  warning: string;
  warningSurface: string;
  success: string;
  info: string;
  focus: string;
  overlay: string;
  badge: string;
  badgeText: string;
  /** Behind a video, and the text on it, in every theme. */
  video: string;
  videoText: string;
}

/** The themes the app ships. `system` is a preference, not a theme: it resolves to light or dark. */
export type ThemeName = 'light' | 'dark' | 'highContrast';

/** What the person picked in Preferences. */
export type ThemePreference = 'system' | 'light' | 'dark' | 'highContrast';

export const THEME_PREFERENCES: ThemePreference[] = ['system', 'light', 'dark', 'highContrast'];

/** The brand palette (assets/brand/BRAND-GUIDE.md). Stone is for borders only, never for text. */
export const BRAND = { forest: '#2D6048', sage: '#87AC94', ink: '#1D2722', chalk: '#F4F6F2', mist: '#E2E8E1', stone: '#7D8A80' };

const VIDEO = { video: '#0C110E', videoText: BRAND.mist };

// Contrast targets, checked for every pair the app draws in src/__tests__/contrast.test.ts: body text 7:1; muted,
// link, status, and banner text 4.5:1; control boundaries and the timeline 3:1; high contrast 7:1 for everything readable.
export const palettes: Record<ThemeName, Palette> = {
  light: {
    ...VIDEO,
    background: BRAND.chalk,
    surface: '#FFFFFF',
    surfaceRaised: '#FFFFFF',
    border: '#D6DDD5',
    control: BRAND.stone,
    track: '#D6DDD5',
    text: BRAND.ink,
    textMuted: '#536058',
    textInverse: BRAND.chalk,
    primary: BRAND.forest,
    primaryText: BRAND.chalk,
    danger: '#B3261E',
    dangerText: '#FFFFFF',
    warning: '#8A4B08',
    warningSurface: '#FCF2DC',
    success: '#1E7040',
    info: '#2A5C85',
    focus: BRAND.forest,
    overlay: 'rgba(29,39,34,0.5)',
    badge: '#B3261E',
    badgeText: '#FFFFFF',
  },
  dark: {
    ...VIDEO,
    background: '#141B17',
    surface: BRAND.ink,
    surfaceRaised: '#27332D',
    border: '#3A473F',
    control: '#87958B',
    track: '#36433B',
    text: BRAND.mist,
    textMuted: '#A7B4AA',
    textInverse: BRAND.ink,
    primary: BRAND.sage,
    primaryText: '#141B17',
    danger: '#F59A92',
    dangerText: '#141B17',
    warning: '#E8BC62',
    warningSurface: '#332A12',
    success: '#7FCF97',
    info: '#93BEE6',
    focus: BRAND.sage,
    overlay: 'rgba(0,0,0,0.6)',
    badge: '#C93A31',
    badgeText: '#FFFFFF',
  },
  highContrast: {
    ...VIDEO,
    background: '#000000',
    surface: '#000000',
    surfaceRaised: '#0A0D0B',
    border: '#FFFFFF',
    control: '#FFFFFF',
    track: '#4A4A4A',
    text: '#FFFFFF',
    textMuted: '#E5E5E5',
    textInverse: '#000000',
    primary: '#A9E5BF',
    primaryText: '#000000',
    danger: '#FF8A80',
    dangerText: '#000000',
    warning: '#FFD60A',
    warningSurface: '#100C00',
    success: '#7CFC8A',
    info: '#8FD6FF',
    focus: '#FFD60A',
    overlay: 'rgba(0,0,0,0.85)',
    badge: '#FFD60A',
    badgeText: '#000000',
  },
};

/**
 * Resolve a preference against the device scheme. Following the system in dark mode with the system's "more contrast"
 * setting on gives the high-contrast theme. The light theme already meets the high-contrast targets for body text.
 */
export function resolveTheme(preference: ThemePreference, deviceScheme: 'light' | 'dark' | null | undefined, increasedContrast = false): ThemeName {
  if (preference !== 'system') return preference;
  if (deviceScheme !== 'dark') return 'light';
  return increasedContrast ? 'highContrast' : 'dark';
}

/** True for themes drawn on a dark background (status bar, navigation chrome, and logo follow it). */
export function isDarkTheme(name: ThemeName): boolean {
  return name !== 'light';
}
