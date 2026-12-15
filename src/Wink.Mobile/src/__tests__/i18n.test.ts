/** Every text exists, in every language, with the same values to fill in. */
import fs from 'fs';
import path from 'path';
import i18n, { LOCALE_NAMES, pickLocale, type LocaleCode } from '@/i18n';
import { mobile } from '@/i18n/mobile';
import { REASON_KEYS } from '@dashboard/shared/alertReasons';

const locales = Object.keys(LOCALE_NAMES) as LocaleCode[];

function flatten(node: object, prefix = ''): Record<string, string> {
  return Object.assign({}, ...Object.entries(node).map(([key, value]) => (typeof value === 'string' ? { [prefix + key]: value } : flatten(value, prefix + key + '.'))));
}
const holes = (text: string) => (text.match(/\{\{\w+\}\}/g) ?? []).sort();
const english = flatten(mobile.en);

// Texts with a count have one key per plural form, such as cameras_one and cameras_other.
const PLURAL = /_(zero|one|two|few|many|other)$/;
const base = (key: string) => key.replace(PLURAL, '');
const plurals = [...new Set(Object.keys(english).filter((key) => PLURAL.test(key)).map(base))];
// The forms a language needs. Spanish, Portuguese, French, and Italian use "many" only for millions, which falls back to
// "other", as in the dashboard's catalogs.
const formsOf = (locale: LocaleCode) => new Intl.PluralRules(locale).resolvedOptions().pluralCategories.filter((form) => !(form === 'many' && ['es', 'pt', 'fr', 'it'].includes(locale))).sort();

const sources = (dir: string): string[] => fs.readdirSync(dir, { withFileTypes: true }).flatMap((x) => (x.name === '__tests__' ? [] : x.isDirectory() ? sources(path.join(dir, x.name)) : /\.tsx?$/.test(x.name) ? [path.join(dir, x.name)] : []));
const code = sources(path.join(__dirname, '..')).map((file) => fs.readFileSync(file, 'utf8')).join('\n');

it.each(locales)('%s has every mobile text', (locale) => {
  const texts = flatten(mobile[locale]);
  const single = (keys: string[]) => keys.filter((key) => !PLURAL.test(key)).sort();
  expect(single(Object.keys(texts))).toEqual(single(Object.keys(english)));
  for (const key of plurals) {
    const forms = Object.keys(texts).filter((k) => base(k) === key && PLURAL.test(k)).map((k) => PLURAL.exec(k)![1]).sort();
    expect([key, forms]).toEqual([key, formsOf(locale)]);
  }
  for (const [key, text] of Object.entries(texts)) {
    const source = english[key] ?? english[base(key) + '_other'];
    // A form for exactly one, such as "an hour", may leave the number out.
    const expected = holes(source).filter((hole) => !(hole === '{{count}}' && !key.endsWith('_other') && !text.includes('{{count}}')));
    expect([key, holes(text)]).toEqual([key, expected]);
    expect(text.trim()).not.toBe('');
    expect(text).not.toMatch(/[\u2013\u2014]/);
  }
});

const GROUPS = 'mobile|common|login|errors|nav|home|form|events|cameras|live|account|appearance|topbar|server';
it.each(locales)('%s has a text for every key in the code', (locale) => {
  const used = new Set([...code.matchAll(new RegExp(`'((?:${GROUPS})\\.[\\w.]*\\w)'`, 'g'))].map((m) => m[1]));
  expect(used.size).toBeGreaterThan(150);
  const has = (key: string) => typeof i18n.getResource(locale, 'translation', key) === 'string' || typeof i18n.getResource(locale, 'translation', key + '_other') === 'string';
  expect([...used].filter((key) => !has(key))).toEqual([]);
});

it('has a text for every value that the server can send', () => {
  const values = {
    'mobile.cameraStatus': ['Unknown', 'Online', 'Offline', 'NeedsSignIn', 'Disabled'],
    'mobile.clipStatus': ['Processing', 'Ready', 'Failed'],
    'mobile.eventType': ['Motion', 'CameraOffline', 'CameraOnline', 'CameraDiscovered'],
    'enums.recordingMode': ['Off', 'Continuous', 'Motion'],
    'mobile.alerts.reasons': [...REASON_KEYS],
  };
  for (const [group, names] of Object.entries(values)) for (const name of names) expect([group, name, typeof i18n.getResource('en', 'translation', group + '.' + name)]).toEqual([group, name, 'string']);
});

it('has no mobile text that nothing uses', () => {
  const dynamic = /^(cameraStatus|clipStatus|eventType|alerts\.reasons)\./;
  expect([...new Set(Object.keys(english).map(base))].filter((key) => !dynamic.test(key) && !code.includes("'mobile." + key + "'"))).toEqual([]);
});

it('picks a supported language', () => {
  expect([pickLocale('pt-BR'), pickLocale('zh_Hans_CN'), pickLocale('xx'), pickLocale(null)]).toEqual(['pt', 'zh', 'en', 'en']);
});
