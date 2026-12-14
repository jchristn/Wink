import Constants from 'expo-constants';
import * as Notifications from 'expo-notifications';
import { Platform } from 'react-native';
import type { NotificationDevice, NotificationDeviceRegister, NotificationDeviceUpdate } from '@dashboard/shared/types';
import { PREF_KEYS, readPref, removePref, writePref } from '@/storage/session';

/** The Android channel that alerts arrive on. The server sends every alert to it, and app.config.ts makes it the default. */
export const ALERT_CHANNEL = 'motion';

/** Whether the phone shows Wink's notifications: yes, not asked yet (or may ask again), or refused in the system settings. */
export type AlertPermission = 'granted' | 'ask' | 'refused';

/** The Expo project that push tokens belong to. Expo's push service sends only to tokens of this project. */
function projectId(): string | undefined {
  const extra = Constants.expoConfig?.extra as { eas?: { projectId?: string } } | undefined;
  return extra?.eas?.projectId;
}

/**
 * False for builds that can never get a push: those signed by a personal Apple team, which has no push entitlement, and
 * builds without an Expo project.
 */
export function pushAvailable(): boolean {
  const extra = Constants.expoConfig?.extra as { pushAvailable?: boolean } | undefined;
  return extra?.pushAvailable !== false && !!projectId();
}

function toPermission(status: Notifications.NotificationPermissionsStatus): AlertPermission {
  if (status.granted || status.ios?.status === Notifications.IosAuthorizationStatus.PROVISIONAL) return 'granted';
  return status.canAskAgain ? 'ask' : 'refused';
}

/** What the phone allows now. Never shows a prompt. */
export async function readPermission(): Promise<AlertPermission> {
  return toPermission(await Notifications.getPermissionsAsync());
}

/**
 * Android's channel for alerts, named in the app language. Android 13 asks for permission only once a channel exists,
 * and setting it again renames it after a language change.
 */
export async function prepareChannel(name: string): Promise<void> {
  if (Platform.OS !== 'android') return;
  await Notifications.setNotificationChannelAsync(ALERT_CHANNEL, { name, importance: Notifications.AndroidImportance.HIGH, sound: 'default' });
}

/** Ask the person whether Wink may show notifications. Called only from the Alerts screen, never at launch. */
export async function askPermission(channelName: string): Promise<AlertPermission> {
  await prepareChannel(channelName);
  return toPermission(await Notifications.requestPermissionsAsync({ ios: { allowAlert: true, allowSound: true, allowBadge: false } }));
}

/** This phone's Expo push token. Fails on builds and devices that cannot get pushes. */
export async function pushToken(): Promise<string> {
  const id = projectId();
  if (!id) throw new Error('No Expo project');
  return (await Notifications.getExpoPushTokenAsync({ projectId: id })).data;
}

/** What the app sends when it registers: the token, the platform, a name for the Phones list, and the language of alerts. */
export function registration(token: string, locale: string): NotificationDeviceRegister {
  return {
    PushToken: token,
    Platform: Platform.OS === 'ios' ? 'Ios' : 'Android',
    Name: Constants.deviceName || (Platform.OS === 'ios' ? 'iPhone' : 'Android'),
    AppVersion: Constants.expoConfig?.version ?? null,
    Locale: locale,
  };
}

/** A device's settings as an update, keeping its camera list. */
export function updateOf(device: NotificationDevice): NotificationDeviceUpdate {
  return {
    Name: device.Name,
    AllCameras: device.AllCameras,
    MotionAlerts: device.MotionAlerts,
    OfflineAlerts: device.OfflineAlerts,
    QuietStartMinute: device.QuietStartMinute,
    QuietEndMinute: device.QuietEndMinute,
    PausedUntilUtc: device.PausedUntilUtc,
  };
}

interface SavedDevice {
  url: string;
  id: string;
}

/** This phone's device ID at the server it is signed in to, if it registered there. */
export async function readDeviceId(url: string): Promise<string | null> {
  try {
    const saved = JSON.parse((await readPref(PREF_KEYS.alertDevice)) ?? 'null') as SavedDevice | null;
    return saved && saved.url === url && typeof saved.id === 'string' ? saved.id : null;
  } catch {
    return null;
  }
}

export async function saveDeviceId(url: string, id: string): Promise<void> {
  const saved: SavedDevice = { url, id };
  await writePref(PREF_KEYS.alertDevice, JSON.stringify(saved));
}

export function forgetDeviceId(): Promise<void> {
  return removePref(PREF_KEYS.alertDevice);
}

/** What an alert carries besides its text. Test alerts have no event. */
export interface AlertData {
  EventId?: string | null;
  CameraId?: string | null;
  EventType?: string | null;
}

/** Where a tapped alert leads: the event, the Alerts screen for a test alert, or nowhere. */
export function alertTarget(data: AlertData | null | undefined): { pathname: '/event/[id]'; params: { id: string } } | '/alerts' | null {
  if (!data) return null;
  if (data.EventType === 'Test') return '/alerts';
  return typeof data.EventId === 'string' && data.EventId ? { pathname: '/event/[id]', params: { id: data.EventId } } : null;
}
