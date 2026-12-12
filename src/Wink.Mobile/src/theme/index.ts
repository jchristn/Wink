import { useColorScheme } from 'react-native';

const light = { bg: '#f1f5f9', surface: '#ffffff', border: '#d5dde8', text: '#0f172a', muted: '#475569', primary: '#2563eb', onPrimary: '#ffffff', success: '#15803d', danger: '#b91c1c', warning: '#b45309' };
const dark: typeof light = { bg: '#0b1120', surface: '#131c2e', border: '#2a3850', text: '#e8eef8', muted: '#a3b1c6', primary: '#7aa7ff', onPrimary: '#0b1120', success: '#4ade80', danger: '#fca5a5', warning: '#fbbf24' };

export type Colors = typeof light;

/** Colors for the device's light or dark setting. */
export function useColors(): Colors {
  return useColorScheme() === 'dark' ? dark : light;
}
