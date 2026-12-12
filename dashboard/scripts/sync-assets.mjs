// Makes the small logo, glyph, and favicon files in public/ from the brand artwork in ../assets/brand. The artwork is
// only trimmed and scaled down in proportion, never recolored and never put on a tile (see BRAND-GUIDE.md).
//
// The results are part of the repository, because the Docker build sees only this folder.
import { existsSync, mkdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { decodePng, encodeIco, encodePng, shrink, trim } from './png.mjs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const source = join(root, '..', 'assets', 'brand');
const target = join(root, 'public', 'brand');

// At least twice the size shown on the page, for sharp edges on dense screens.
const OUTPUTS = [
  { from: 'logos/wink-logo-for-light-background.png', to: 'logo-light.png', size: { maxHeight: 128 } },
  { from: 'logos/wink-logo-for-dark-background.png', to: 'logo-dark.png', size: { maxHeight: 128 } },
  { from: 'glyphs/wink-glyph-forest.png', to: 'glyph-light.png', size: { maxWidth: 160 } },
  { from: 'glyphs/wink-glyph-sage.png', to: 'glyph-dark.png', size: { maxWidth: 160 } },
  { from: 'glyphs/wink-glyph-forest.png', to: 'favicon-light.png', size: { maxWidth: 64, square: true } },
  { from: 'glyphs/wink-glyph-sage.png', to: 'favicon-dark.png', size: { maxWidth: 64, square: true } },
  { from: 'glyphs/wink-glyph-forest.png', to: '../favicon.ico', size: { maxWidth: 32, square: true }, encode: encodeIco }
];

if (!existsSync(source)) {
  console.log('[sync-assets] ../assets/brand not found; using the files in public/');
} else {
  mkdirSync(target, { recursive: true });
  const read = new Map();
  let made = 0;
  for (const { from, to, size, encode = encodePng } of OUTPUTS) {
    const [input, output] = [join(source, from), join(target, to)];
    if (!process.argv.includes('--force') && existsSync(output) && statSync(output).mtimeMs >= statSync(input).mtimeMs) continue;
    if (!read.has(from)) read.set(from, trim(decodePng(readFileSync(input))));
    writeFileSync(output, encode(shrink(read.get(from), size)));
    made += 1;
  }
  console.log(made ? '[sync-assets] made ' + made + ' brand files' : '[sync-assets] brand files are up to date');
}
