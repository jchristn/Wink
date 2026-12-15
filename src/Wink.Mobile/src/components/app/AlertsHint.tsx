import { router } from 'expo-router';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Banner } from '@/components/ui';
import { useNotifications } from '@/notifications/NotificationsProvider';
import { PREF_KEYS, readPref, writePref } from '@/storage/session';

/**
 * Points a person who has never been asked about notifications to the Alerts screen, which explains the system prompt
 * before it shows. It never asks by itself. Tapping it or closing it hides it for good on this device.
 */
export function AlertsHint() {
  const { t } = useTranslation();
  const { permission, state, off } = useNotifications();
  const [hidden, setHidden] = useState(true);
  useEffect(() => {
    let live = true;
    readPref(PREF_KEYS.alertsHint)
      .catch(() => 'hidden')
      .then((value) => {
        if (live) setHidden(value !== null);
      });
    return () => {
      live = false;
    };
  }, []);
  if (hidden || permission !== 'ask' || off !== false || state === 'unavailable') return null;
  const hide = () => {
    setHidden(true);
    void writePref(PREF_KEYS.alertsHint, 'hidden').catch(() => undefined);
  };
  return (
    <Banner
      testID="alerts-hint"
      tone="info"
      title={t('mobile.alerts.hintTitle')}
      message={t('mobile.alerts.hintMessage')}
      actionLabel={t('mobile.alerts.hintAction')}
      onAction={() => {
        hide();
        // With the More page under Alerts, as when it is opened from More. Without it, the More tab's stack starts at
        // Alerts with no way back, and on iOS the notification prompt then left the app unable to take a touch.
        router.push('/alerts', { withAnchor: true });
      }}
      onDismiss={hide}
      dismissLabel={t('common.dismiss')}
    />
  );
}
