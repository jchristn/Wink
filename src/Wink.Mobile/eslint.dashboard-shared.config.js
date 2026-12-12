// Lints the dashboard modules the app shares against the sharing contract only. Run: npm run lint:shared
const path = require('path');
const { defineConfig } = require('eslint/config');
const tsParser = require('@typescript-eslint/parser');
const shared = require('./eslint.shared.js');

module.exports = defineConfig([
  { basePath: path.join('dashboard', 'src'), files: ['shared/**/*.ts'], languageOptions: { parser: tsParser }, linterOptions: { reportUnusedDisableDirectives: 'off' }, rules: shared.rules },
]);
