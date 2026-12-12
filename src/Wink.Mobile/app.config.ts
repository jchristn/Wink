import type { ConfigContext, ExpoConfig } from 'expo/config';
import { withEntitlementsPlist, type ConfigPlugin } from 'expo/config-plugins';

// Store identity and build settings. Private values (Apple team, App Store Connect app id, Expo owner, reviewer
// credentials) never go in this repository: set them as environment or EAS variables, and keep notes in the git-ignored
// store-private.local.md next to this file.
//   - BUNDLE_ID: the iOS bundle identifier and Android application id. Permanent once a store record exists.
//   - WINK_MOBILE_EAS_OWNER / WINK_MOBILE_EAS_PROJECT_ID: the Expo account and project from `npx eas-cli init`.
const BUNDLE_ID = process.env.WINK_MOBILE_BUNDLE_ID || 'ai.latticetech.wink';
const EAS_OWNER: string | undefined = process.env.WINK_MOBILE_EAS_OWNER || undefined;
const EAS_PROJECT_ID: string | undefined = process.env.WINK_MOBILE_EAS_PROJECT_ID || undefined;

// development, preview, or production; set per build profile in eas.json.
const APP_VARIANT = process.env.APP_VARIANT || 'development';

// On-device testing with a free personal Apple team. The build then uses <BUNDLE_ID>.dev, so the personal team never
// registers the store id, and drops entitlements a personal team cannot sign. Never used for store builds.
const LOCAL_TEAM_ID: string | undefined = process.env.WINK_MOBILE_LOCAL_TEAM_ID || undefined;
const IOS_BUNDLE_ID = LOCAL_TEAM_ID ? BUNDLE_ID + '.dev' : BUNDLE_ID;
const withoutPersonalTeamEntitlements: ConfigPlugin = (cfg) =>
  withEntitlementsPlist(cfg, (mod) => {
    delete mod.modResults['aps-environment'];
    delete mod.modResults['com.apple.developer.associated-domains'];
    return mod;
  });

// Kept in step with the Wink release. Build numbers come from EAS (appVersionSource remote, autoIncrement).
const VERSION = '0.1.0';
const BRAND = '#1f3a5f';

const buildConfig = ({ config }: ConfigContext): ExpoConfig => ({
  ...config,
  name: 'Wink',
  slug: 'wink-mobile',
  ...(EAS_OWNER ? { owner: EAS_OWNER } : null),
  platforms: ['ios', 'android'],
  version: VERSION,
  scheme: 'wink',
  orientation: 'default',
  icon: './assets/images/icon.png',
  userInterfaceStyle: 'automatic',
  ios: {
    bundleIdentifier: IOS_BUNDLE_ID,
    ...(LOCAL_TEAM_ID ? { appleTeamId: LOCAL_TEAM_ID } : null),
    supportsTablet: true,
    config: { usesNonExemptEncryption: false },
    infoPlist: {
      // The server is self-hosted at an address the user types, often plain HTTP on a home network, so ATS cannot be
      // scoped to known domains. The app warns about every http:// server.
      NSAppTransportSecurity: { NSAllowsArbitraryLoads: true },
      NSLocalNetworkUsageDescription: 'Wink connects to your camera server on the local network.',
    },
  },
  android: {
    package: BUNDLE_ID,
    adaptiveIcon: { backgroundColor: BRAND, foregroundImage: './assets/images/adaptive-foreground.png' },
    predictiveBackGestureEnabled: false,
    blockedPermissions: ['com.google.android.gms.permission.AD_ID'],
  },
  plugins: [
    'expo-router',
    './plugins/withSceneLifecycle',
    './plugins/withAndroidRecentsPrivacy',
    ['expo-splash-screen', { backgroundColor: BRAND, image: './assets/images/splash-icon.png', imageWidth: 160 }],
    ['expo-secure-store', { faceIDPermission: false }],
    'expo-localization',
    ['expo-video', { supportsBackgroundPlayback: false, supportsPictureInPicture: false }],
    // Android blocks plain HTTP by default and cannot scope an exception to home network addresses.
    ['expo-build-properties', { android: { usesCleartextTraffic: true } }],
  ],
  experiments: { reactCompiler: true, tsconfigPaths: false },
  extra: { appVariant: APP_VARIANT, eas: EAS_PROJECT_ID ? { projectId: EAS_PROJECT_ID } : undefined },
});

export default (context: ConfigContext): ExpoConfig => {
  const built = buildConfig(context);
  return LOCAL_TEAM_ID ? withoutPersonalTeamEntitlements(built) : built;
};
