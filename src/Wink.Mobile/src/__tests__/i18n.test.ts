/** Every text exists, in every language, with the same values to fill in. */
import fs from 'fs';
import path from 'path';
import i18n, { LOCALE_NAMES, pickLocale, type LocaleCode } from '@/i18n';
import { mobile } from '@/i18n/mobile';

const locales = Object.keys(LOCALE_NAMES) as LocaleCode[];

function flatten(node: object, prefix = ''): Record<string, string> {
  return Object.assign({}, ...Object.entries(node).map(([key, value]) => (typeof value === 'string' ? { [prefix + key]: value } : flatten(value, prefix + key + '.'))));
}
const holes = (text: string) => (text.match(/\{\{\w+\}\}/g) ?? []).sort();
const english = flatten(mobile.en);

const sources = (dir: string): string[] => fs.readdirSync(dir, { withFileTypes: true }).flatMap((x) => (x.name === '__tests__' ? [] : x.isDirectory() ? sources(path.join(dir, x.name)) : /\.tsx?$/.test(x.name) ? [path.join(dir, x.name)] : []));
const code = sources(path.join(__dirname, '..')).map((file) => fs.readFileSync(file, 'utf8')).join('\n');

it.each(locales)('%s has every mobile text', (locale) => {
  const texts = flatten(mobile[locale]);
  expect(Object.keys(texts).sort()).toEqual(Object.keys(english).sort());
  for (const [key, text] of Object.entries(texts)) {
    expect([key, holes(text)]).toEqual([key, holes(english[key])]);
    expect(text.trim()).not.toBe('');
    expect(text).not.toMatch(/\u2014/);
  }
});

const GROUPS = 'mobile|common|login|errors|nav|home|form|events|cameras|live|account|appearance|topbar|server';
it.each(locales)('%s has a text for every key in the code', (locale) => {
  const used = new Set([...code.matchAll(new RegExp(`'((?:${GROUPS})\\.[\\w.]*\\w)'`, 'g'))].map((m) => m[1]));
  expect(used.size).toBeGreaterThan(150);
  expect([...used].filter((key) => typeof i18n.getResource(locale, 'translation', key) !== 'string')).toEqual([]);
});

it('has a text for every value that the server can send', () => {
  const values = {
    'mobile.cameraStatus': ['Unknown', 'Online', 'Offline', 'NeedsSignIn', 'Disabled'],
    'mobile.clipStatus': ['Processing', 'Ready', 'Failed'],
    'mobile.eventType': ['Motion', 'CameraOffline', 'CameraOnline', 'CameraDiscovered'],
    'enums.recordingMode': ['Off', 'Continuous', 'Motion'],
  };
  for (const [group, names] of Object.entries(values)) for (const name of names) expect([group, name, typeof i18n.getResource('en', 'translation', group + '.' + name)]).toEqual([group, name, 'string']);
});

it('has no mobile text that nothing uses', () => {
  const dynamic = /^(cameraStatus|clipStatus|eventType)\./;
  expect(Object.keys(english).filter((key) => !dynamic.test(key) && !code.includes("'mobile." + key + "'"))).toEqual([]);
});

it('picks a supported language', () => {
  expect([pickLocale('pt-BR'), pickLocale('zh_Hans_CN'), pickLocale('xx'), pickLocale(null)]).toEqual(['pt', 'zh', 'en', 'en']);
});
