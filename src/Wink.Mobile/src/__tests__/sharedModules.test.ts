/** Every module shared with the dashboard loads under React Native and uses no browser globals. */
import fs from 'fs';
import path from 'path';

const { sharedDir } = require('../../sharing.config') as { sharedDir: string };
const files = fs.readdirSync(sharedDir).filter((f) => f.endsWith('.ts') && !f.endsWith('.test.ts'));

it('covers the client and the types', () => {
  expect(files).toEqual(expect.arrayContaining(['client.ts', 'types.ts', 'cameraUrl.ts', 'playback.ts', 'localDay.ts']));
});

it.each(files)('%s loads and is host-agnostic', (file) => {
  expect(require(path.join(sharedDir, file))).toBeTruthy();
  const code = fs.readFileSync(path.join(sharedDir, file), 'utf8').replace(/(^|[^:])\/\/.*$/gm, '$1');
  expect(code).not.toMatch(/\b(window|document|localStorage|sessionStorage|navigator)\.|import\.meta|from 'react-dom/);
});
