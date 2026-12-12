import { getLocales } from 'expo-localization';
import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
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
import { readLocale, writeLocale } from '@/storage/session';

// The dashboard's translation catalogs. Names are written in their own language.
const CATALOGS = { en, es, pt, fr, it, de, zh, ar, ru, ms, hi, ja };
export type LocaleCode = keyof typeof CATALOGS;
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
  return code in CATALOGS ? (code as LocaleCode) : 'en';
}

i18n.use(initReactI18next).init({
  resources: Object.fromEntries(Object.entries(CATALOGS).map(([code, translation]) => [code, { translation }])),
  lng: pickLocale(getLocales()[0]?.languageTag),
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
  initAsync: false,
});

/** Apply the language the person chose earlier, if any. */
export async function restoreLocale(): Promise<void> {
  const saved = await readLocale();
  if (saved) await i18n.changeLanguage(pickLocale(saved));
}

export async function changeLocale(code: LocaleCode): Promise<void> {
  await i18n.changeLanguage(code);
  await writeLocale(code);
}

export default i18n;
