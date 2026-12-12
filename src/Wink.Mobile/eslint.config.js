// Expo's rules for the app, plus the sharing contract: the app never reaches for browser globals either.
const { defineConfig } = require('eslint/config');
const expoConfig = require('eslint-config-expo/flat');
const globals = require('globals');
const shared = require('./eslint.shared.js');

module.exports = defineConfig([
  expoConfig,
  { ignores: ['dist/*', 'ios/*', 'android/*', '.expo/*', 'coverage/*', 'node_modules/*'] },
  { files: ['*.js'], languageOptions: { globals: { ...globals.node, ...globals.jest } } },
  {
    files: ['**/*.{ts,tsx}'],
    rules: { '@typescript-eslint/no-explicit-any': 'error', 'no-console': ['error', { allow: ['warn', 'error'] }], 'import/no-unresolved': 'off', 'import/no-named-as-default-member': 'off' },
  },
  // These hooks load data when a screen opens; showing the spinner at once is intended.
  { files: ['src/data/*.ts', 'src/auth/*.tsx'], rules: { 'react-hooks/set-state-in-effect': 'off' } },
  { files: ['src/__tests__/**'], rules: { '@typescript-eslint/no-require-imports': 'off' } },
  { files: ['src/**/*.{ts,tsx}'], ignores: ['src/__tests__/**', 'src/test/**'], rules: shared.rules },
]);
