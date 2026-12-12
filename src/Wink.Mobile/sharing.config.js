// What the mobile app shares with the web dashboard. One list, read by Metro, Jest, ESLint, and
// src/__tests__/sharedModules.test.ts.
//
// Shared: every module in dashboard/src/shared (API client, types, playback and calendar helpers, URL checks) and the translation
// catalogs in dashboard/src/i18n/locales. Shared modules must be host-agnostic: no window, document, localStorage,
// navigator, import.meta, or react-dom.
const path = require('path');

const dashboardSrc = path.resolve(__dirname, '..', '..', 'dashboard', 'src');

module.exports = { dashboardSrc, sharedDir: path.join(dashboardSrc, 'shared') };
