import { getLocales } from 'expo-localization';
import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import { I18nManager } from 'react-native';
import ar from '@dashboard/i18n/locales/ar.json';
import de from '@dashboard/i18n/locales/de.json';
import en from '@dashboard/i18n/locales/en.json';
import es from '@dashboard/i18n/locales/es.json';
import fr from '@dashboard/i18n/locales/fr.json';
import hi from '@dashboard/i18n/locales/hi.json';
import it from '@dashboard/i18n/locales/it.json';
import ja from '@dashboard/i18n/locales/ja.json';
import ms from '@dashboard/i18n/locales/ms.json';
import pt from '@dashboard/i18n/locales/pt.json';
import ru from '@dashboard/i18n/locales/ru.json';
import zh from '@dashboard/i18n/locales/zh.json';
import { PREF_KEYS, readPref, writePref } from '@/storage/session';
import { mobile } from './mobile';

// The dashboard's translation catalogs, plus the app's own texts under `mobile`.
const SHARED = { en, es, pt, fr, it, de, zh, ar, ru, ms, hi, ja };
export type LocaleCode = keyof typeof SHARED;

/** Languages in their own name. */
export const LOCALE_NAMES: Record<LocaleCode, string> = {
  en: 'English',
  es: 'Español',
  pt: 'Português',
  fr: 'Français',
  it: 'Italiano',
  de: 'Deutsch',
  zh: '简体中文',
  ar: 'العربية',
  ru: 'Русский',
  ms: 'Bahasa Melayu',
  hi: 'हिन्दी',
  ja: '日本語',
};

/** The supported locale for a language tag, or English. */
export function pickLocale(tag: string | null | undefined): LocaleCode {
  const code = String(tag || '').toLowerCase().split(/[-_]/)[0];
  return code in SHARED ? (code as LocaleCode) : 'en';
}

i18n.use(initReactI18next).init({
  resources: Object.fromEntries((Object.keys(SHARED) as LocaleCode[]).map((code) => [code, { translation: { ...SHARED[code], mobile: mobile[code] } }])),
  lng: pickLocale(getLocales()[0]?.languageTag),
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
  initAsync: false,
});

/** Mirror the layout for Arabic. React Native applies this when the app starts next, so the result says if it must. */
function applyDirection(code: LocaleCode): boolean {
  const rtl = code === 'ar';
  I18nManager.allowRTL(rtl);
  if (I18nManager.isRTL === rtl) return false;
  I18nManager.forceRTL(rtl);
  return true;
}

/** Apply the language the person chose earlier, if any. */
export async function restoreLocale(): Promise<void> {
  const saved = await readPref(PREF_KEYS.locale);
  if (saved) await i18n.changeLanguage(pickLocale(saved));
  applyDirection(pickLocale(i18n.language));
}

/** Change the language. True when the app must be started again to mirror the layout. */
export async function changeLocale(code: LocaleCode): Promise<boolean> {
  await i18n.changeLanguage(code);
  await writePref(PREF_KEYS.locale, code);
  return applyDirection(code);
}

export default i18n;
