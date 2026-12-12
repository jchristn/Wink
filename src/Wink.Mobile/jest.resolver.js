// Mirrors metro.config.js: bare imports made from shared dashboard modules resolve from this project.
const path = require('path');
const { dashboardSrc } = require('./sharing.config');

module.exports = (request, options) => {
  const fromShared = typeof options.basedir === 'string' && (options.basedir + path.sep).startsWith(dashboardSrc + path.sep);
  const bare = !request.startsWith('.') && !path.isAbsolute(request);
  return options.defaultResolver(request, fromShared && bare ? { ...options, basedir: __dirname } : options);
};
