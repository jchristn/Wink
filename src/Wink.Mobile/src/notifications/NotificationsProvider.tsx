import * as Notifications from 'expo-notifications';
import { router } from 'expo-router';
import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { AppState } from 'react-native';
import { useTranslation } from 'react-i18next';
import { ApiError } from '@dashboard/shared/client';
import type { NotificationDevice } from '@dashboard/shared/types';
import { useAuth, useClient } from '@/auth/AuthContext';
import { useHome } from '@/data/HomeContext';
import { PREF_KEYS, readPref, removePref, writePref } from '@/storage/session';
import {
  alertTarget,
  askPermission,
  forgetDeviceId,
  prepareChannel,
  pushAvailable,
  pushToken,
  readDeviceId,
  readPermission,
  registration,
  saveDeviceId,
  updateOf,
  type AlertData,
  type AlertPermission,
} from './registration';

/**
 * Where this phone stands with alerts: `unavailable` when this build or device cannot get a push token, `registering`
 * while it tells the server, `ready` when the server knows it, `failed` when the server could not be told.
 */
export type AlertState = 'idle' | 'unavailable' | 'registering' | 'ready' | 'failed';

interface NotificationsValue {
  /** Null until the phone has answered. */
  permission: AlertPermission | null;
  state: AlertState;
  /** This phone's record at the server, once registered. */
  device: NotificationDevice | null;
  error: unknown;
  /** True when the person turned alerts off on this device, for the server it is signed in to. Null until read. */
  off: boolean | null;
  /** Ask for permission when it may be asked, then register. Also undoes `disable`. */
  enable: () => Promise<void>;
  /** Remove this device from the server's phones and keep it off, until `enable`. */
  disable: () => Promise<void>;
  /** Register again, such as after a failure. */
  retry: () => Promise<void>;
  /** Keep the record the server returned after a change. */
  setDevice: (device: NotificationDevice) => void;
  /** Counts alerts that arrived while the app was in front, so that lists can refresh. */
  received: number;
}

const NotificationsContext = createContext<NotificationsValue | null>(null);

// While Wink is in front, an alert still shows as a banner, and it is in the list of notifications.
Notifications.setNotificationHandler({
  handleNotification: async () => ({ shouldShowBanner: true, shouldShowList: true, shouldPlaySound: true, shouldSetBadge: false }),
});

/**
 * Alerts on this phone. Registers with the server when the person has allowed notifications, again when the push token or
 * the app language changes, and removes the phone at sign-out. A tapped alert opens its event, or the Alerts screen for a
 * test alert, both while the app runs and when the tap started it.
 */
export function NotificationsProvider({ children }: { children: ReactNode }) {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { serverUrl, addSignOutTask } = useAuth();
  const { refresh: refreshHome } = useHome();
  const [permission, setPermission] = useState<AlertPermission | null>(null);
  const [state, setState] = useState<AlertState>(() => (pushAvailable() ? 'idle' : 'unavailable'));
  const [device, setDevice] = useState<NotificationDevice | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [received, setReceived] = useState(0);
  const [off, setOff] = useState<boolean | null>(null);
  const language = i18n.language;
  const channelName = t('mobile.alerts.channel');

  // The latest values, for listeners that live as long as the provider.
  const latest = useRef({ client, serverUrl, language, channelName, device, off });
  useEffect(() => {
    latest.current = { client, serverUrl, language, channelName, device, off };
  });

  const registering = useRef(false);
  const register = useCallback(async () => {
    if (registering.current) return;
    if (!pushAvailable()) return setState('unavailable');
    registering.current = true;
    setState('registering');
    setError(null);
    try {
      const { client: c, serverUrl: url, language: locale, channelName: name } = latest.current;
      let token: string;
      try {
        await prepareChannel(name);
        token = await pushToken();
      } catch {
        // A simulator without push, or a build without Firebase settings or the push entitlement.
        return setState('unavailable');
      }
      try {
        const saved = await c.registerNotificationDevice(registration(token, locale));
        await saveDeviceId(url, saved.Id);
        setDevice(saved);
        setState('ready');
      } catch (err) {
        setError(err);
        setState('failed');
      }
    } finally {
      registering.current = false;
    }
  }, []);

  // Removes this device from the server's phones. `strict` reports a failure; otherwise the ID is kept and the removal is
  // tried again the next time the app comes to the front. A device the server no longer has counts as removed.
  const unregister = useCallback(async (strict: boolean) => {
    const { client: c, serverUrl: url, device: known } = latest.current;
    const id = known?.Id ?? (await readDeviceId(url));
    if (id) {
      try {
        await c.removeNotificationDevice(id);
      } catch (err) {
        if (!(err instanceof ApiError && err.status === 404)) {
          if (strict) throw err;
          return;
        }
      }
    }
    await forgetDeviceId();
    setDevice(null);
    setState(pushAvailable() ? 'idle' : 'unavailable');
  }, []);

  // Read what the device allows, and register when it allows alerts and the person has not turned them off here. Again
  // when the app returns to the front, because the person may have changed it in the system settings. When they have
  // taken the permission away, the server stops sending to this device.
  const allows = useCallback(
    async (now: AlertPermission | null) => {
      if (!now) return setState('unavailable');
      setPermission(now);
      if (now !== 'granted') {
        if (latest.current.device || (await readDeviceId(latest.current.serverUrl))) await unregister(false);
        return;
      }
      if (!latest.current.off && !latest.current.device) await register();
    },
    [register, unregister]
  );

  useEffect(() => {
    const check = async () => {
      const stored = await readPref(PREF_KEYS.alertsOff).catch(() => null);
      const isOff = stored !== null && stored === (latest.current.serverUrl ?? '');
      latest.current.off = isOff;
      setOff(isOff);
      await allows(await readPermission().catch(() => null));
    };
    void check();
    const subscription = AppState.addEventListener('change', (next) => {
      if (next === 'active') void check();
    });
    return () => subscription.remove();
  }, [allows]);

  const enable = useCallback(async () => {
    if (!pushAvailable()) return setState('unavailable');
    await removePref(PREF_KEYS.alertsOff).catch(() => undefined);
    latest.current.off = false;
    setOff(false);
    let now: AlertPermission;
    try {
      now = permission === 'ask' || permission === null ? await askPermission(latest.current.channelName) : await readPermission();
    } catch {
      return setState('unavailable');
    }
    setPermission(now);
    if (now === 'granted') await register();
  }, [permission, register]);

  const disable = useCallback(async () => {
    await unregister(true);
    await writePref(PREF_KEYS.alertsOff, latest.current.serverUrl ?? '');
    latest.current.off = true;
    setOff(true);
  }, [unregister]);

  // Apple or Google can replace the token at any time. The server needs the new one.
  useEffect(() => {
    const subscription = Notifications.addPushTokenListener(() => {
      if (latest.current.device) void register();
    });
    return () => subscription.remove();
  }, [register]);

  // The server writes each alert in the phone's language, so it hears about a change at once.
  const sentLanguage = useRef<string | null>(null);
  useEffect(() => {
    if (!device || device.Locale === language || sentLanguage.current === language) return;
    sentLanguage.current = language;
    void prepareChannel(channelName).catch(() => undefined);
    client
      .updateNotificationDevice(device.Id, { ...updateOf(device), Locale: language })
      .then(setDevice)
      .catch(() => {
        // Sent again when the app registers next.
      });
  }, [device, language, channelName, client]);

  // Sign-out removes this phone while the session still works, so that it gets no more alerts.
  useEffect(
    () =>
      addSignOutTask(async (c) => {
        const id = latest.current.device?.Id ?? (await readDeviceId(latest.current.serverUrl));
        try {
          if (id) await c.removeNotificationDevice(id);
        } finally {
          await forgetDeviceId();
        }
      }),
    [addSignOutTask]
  );

  // A tapped alert opens what it is about. The cold-start response is read once, and a tap is never handled twice.
  const opened = useRef(new Set<string>());
  useEffect(() => {
    const open = (response: Notifications.NotificationResponse | null) => {
      if (!response || response.actionIdentifier !== Notifications.DEFAULT_ACTION_IDENTIFIER) return;
      const key = response.notification.request.identifier;
      if (opened.current.has(key)) return;
      opened.current.add(key);
      const target = alertTarget(response.notification.request.content.data as AlertData | null);
      if (target) router.navigate(target);
    };
    let live = true;
    Notifications.getLastNotificationResponseAsync()
      .then((response) => {
        if (!live || !response) return;
        open(response);
        return Notifications.clearLastNotificationResponseAsync();
      })
      .catch(() => undefined);
    const subscription = Notifications.addNotificationResponseReceivedListener(open);
    return () => {
      live = false;
      subscription.remove();
    };
  }, []);

  // An alert that arrives while Wink is in front updates the counts and the events list.
  useEffect(() => {
    const subscription = Notifications.addNotificationReceivedListener(() => {
      setReceived((n) => n + 1);
      void refreshHome();
    });
    return () => subscription.remove();
  }, [refreshHome]);

  const value = useMemo<NotificationsValue>(
    () => ({ permission, state, device, error, off, enable, disable, retry: register, setDevice, received }),
    [permission, state, device, error, off, enable, disable, register, received]
  );
  return <NotificationsContext.Provider value={value}>{children}</NotificationsContext.Provider>;
}

export function useNotifications(): NotificationsValue {
  const value = useContext(NotificationsContext);
  if (!value) throw new Error('useNotifications must be used within a NotificationsProvider');
  return value;
}
