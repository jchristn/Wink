// `@dashboard/*` resolves into dashboard/src, which is watched. Bare imports from shared files resolve as if they were
// made from this project, so the dashboard's own node_modules never produce a second React.
const path = require('path');
const { getDefaultConfig } = require('expo/metro-config');
const { dashboardSrc } = require('./sharing.config');

const projectRoot = __dirname;
const config = getDefaultConfig(projectRoot);
config.watchFolders = [...(config.watchFolders || []), dashboardSrc];

const aliases = {
  '@/': path.join(projectRoot, 'src') + path.sep,
  '@dashboard/': dashboardSrc + path.sep,
};
const projectOrigin = path.join(projectRoot, 'package.json');
const upstreamResolve = config.resolver.resolveRequest;
const resolve = (context, name, platform) => (upstreamResolve ? upstreamResolve(context, name, platform) : context.resolveRequest(context, name, platform));

config.resolver.resolveRequest = (context, name, platform) => {
  for (const [prefix, target] of Object.entries(aliases)) {
    if (name.startsWith(prefix)) return context.resolveRequest(context, target + name.slice(prefix.length), platform);
  }
  const fromShared = context.originModulePath.startsWith(dashboardSrc + path.sep);
  if (fromShared && !name.startsWith('.') && !path.isAbsolute(name)) return resolve({ ...context, originModulePath: projectOrigin }, name, platform);
  return resolve(context, name, platform);
};

module.exports = config;
