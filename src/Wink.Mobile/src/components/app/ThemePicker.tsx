import { useTranslation } from 'react-i18next';
import { SelectField } from '@/components/ui';
import { THEME_PREFERENCES } from '@/theme/palette';
import { useTheme } from '@/theme/ThemeContext';

const LABELS = { system: 'appearance.modes.system', light: 'appearance.modes.light', dark: 'appearance.modes.dark', highContrast: 'mobile.prefs.contrast' };

/** Theme choice: follow the device, light, dark, or high contrast. */
export function ThemePicker() {
  const { preference, setPreference } = useTheme();
  const { t } = useTranslation();
  return <SelectField compact testID="theme" label={t('appearance.title')} value={preference} options={THEME_PREFERENCES.map((value) => ({ value, label: t(LABELS[value]) }))} onChange={setPreference} closeLabel={t('common.close')} />;
}
