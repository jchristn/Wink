import fs from 'fs';
import path from 'path';
import type { ConfigContext, ExpoConfig } from 'expo/config';
import { withEntitlementsPlist, type ConfigPlugin } from 'expo/config-plugins';

// Store identity and build settings. Private values (reviewer credentials, console account ids) never go in this
// repository: keep them in the git-ignored store-private.local.md next to this file. The Apple Team ID in eas.json is
// public. See APP_STORE_SUBMISSION.md.
//   - BUNDLE_ID: the iOS bundle identifier and Android application id. Permanent once a store record exists.
//   - WINK_MOBILE_EAS_OWNER / WINK_MOBILE_EAS_PROJECT_ID: the Expo account and project from `npx eas-cli init`. The
//     owner defaults to the Lattice AI Expo account and the project to @joel-christner/wink-mobile, so that a build
//     cannot create a second project.
const BUNDLE_ID = process.env.WINK_MOBILE_BUNDLE_ID || 'ai.latticetech.wink';
const EAS_OWNER: string | undefined = process.env.WINK_MOBILE_EAS_OWNER || 'joel-christner';
const EAS_PROJECT_ID: string | undefined = process.env.WINK_MOBILE_EAS_PROJECT_ID || 'a245e16d-19ad-49d3-bfa3-b3f89a797da9';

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

// Firebase settings for Android push (google-services.json, never committed). EAS builds get the file from the
// GOOGLE_SERVICES_JSON file variable; local builds use secrets/google-services.json when it is there. Without either the
// app still builds, and the Alerts screen says that this copy cannot get alerts.
const LOCAL_GOOGLE_SERVICES = './secrets/google-services.json';
const googleServicesFile = (projectRoot: string): string | undefined =>
  process.env.GOOGLE_SERVICES_JSON || (fs.existsSync(path.join(projectRoot, LOCAL_GOOGLE_SERVICES)) ? LOCAL_GOOGLE_SERVICES : undefined);

// Kept in step with the Wink release, except for a fix in the app alone, which raises only the patch
// number. Build numbers come from EAS (appVersionSource remote, autoIncrement).
const VERSION = '0.3.0';
// Chalk and Ink from the brand guide.
const CHALK = '#F4F6F2';
const INK = '#1D2722';
const FOREST = '#2D6048';
const FACE_ID = 'Wink can ask for Face ID before it shows your cameras.';
const SAVE_PHOTOS = 'Wink saves the clips you choose to your photos.';

const buildConfig = ({ config, projectRoot }: ConfigContext): ExpoConfig => ({
  ...config,
  name: 'Wink',
  slug: 'wink-mobile',
  ...(EAS_OWNER ? { owner: EAS_OWNER } : null),
  platforms: ['ios', 'android'],
  version: VERSION,
  scheme: 'wink',
  orientation: 'default',
  icon: './assets/images/icon.png',
  backgroundColor: CHALK,
  userInterfaceStyle: 'automatic',
  ios: {
    bundleIdentifier: IOS_BUNDLE_ID,
    ...(LOCAL_TEAM_ID ? { appleTeamId: LOCAL_TEAM_ID } : null),
    supportsTablet: true,
    icon: { light: './assets/images/icon.png', dark: './assets/images/icon-dark.png', tinted: './assets/images/icon-tinted.png' },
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
    ...(googleServicesFile(projectRoot) ? { googleServicesFile: googleServicesFile(projectRoot) } : null),
    adaptiveIcon: { backgroundColor: CHALK, foregroundImage: './assets/images/adaptive-foreground.png', monochromeImage: './assets/images/adaptive-monochrome.png' },
    predictiveBackGestureEnabled: false,
    // Clips are added to the photos. The app never reads them, so it does not ask to.
    blockedPermissions: ['com.google.android.gms.permission.AD_ID', ...['IMAGES', 'VIDEO', 'AUDIO', 'VISUAL_USER_SELECTED'].map((x) => 'android.permission.READ_MEDIA_' + x)],
  },
  plugins: [
    'expo-router',
    './plugins/withSceneLifecycle',
    './plugins/withAndroidRecentsPrivacy',
    ['expo-splash-screen', { backgroundColor: CHALK, image: './assets/images/splash-light.png', imageWidth: 200, dark: { backgroundColor: INK, image: './assets/images/splash-dark.png' } }],
    ['expo-secure-store', { faceIDPermission: FACE_ID }],
    // No supportsRTL here: it resets the direction from the phone's language at every start, over the language chosen in Wink.
    // src/i18n sets the direction.
    'expo-localization',
    ['expo-local-authentication', { faceIDPermission: FACE_ID }],
    ['expo-media-library', { photosPermission: false, savePhotosPermission: SAVE_PHOTOS, granularPermissions: [] }],
    ['expo-video', { supportsBackgroundPlayback: false, supportsPictureInPicture: false }],
    // Android blocks plain HTTP by default and cannot scope an exception to home network addresses.
    ['expo-build-properties', { android: { usesCleartextTraffic: true } }],
    // Alerts from the home's Wink server. Android posts them on the motion channel, which the app creates with a high
    // importance so that they show as a banner. Store builds use Apple's production push service.
    [
      'expo-notifications',
      {
        icon: './assets/images/notification-icon.png',
        color: FOREST,
        defaultChannel: 'motion',
        enableBackgroundRemoteNotifications: false,
        mode: APP_VARIANT === 'development' ? 'development' : 'production',
      },
    ],
  ],
  experiments: { reactCompiler: true, tsconfigPaths: false },
  // pushAvailable is false for personal-team builds, which cannot receive pushes; the Alerts screen says so.
  extra: { appVariant: APP_VARIANT, pushAvailable: !LOCAL_TEAM_ID, eas: EAS_PROJECT_ID ? { projectId: EAS_PROJECT_ID } : undefined },
});

export default (context: ConfigContext): ExpoConfig => {
  const built = buildConfig(context);
  return LOCAL_TEAM_ID ? withoutPersonalTeamEntitlements(built) : built;
};
