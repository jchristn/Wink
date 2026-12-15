import { useCallback, useState } from 'react';
import { Linking, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { reasonText } from '@dashboard/shared/alertReasons';
import type { NotificationDelivery, NotificationDevice, NotificationOutcome } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { ClockTimeRow, formatMinute } from '@/components/app/ClockTimeRow';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { useConfirm } from '@/components/app/useConfirm';
import { AppText, Banner, Button, FormActions, LoadingState, Screen, Section, SwitchRow } from '@/components/ui';
import { useHome } from '@/data/HomeContext';
import { useAction } from '@/data/useAction';
import { useFocusRefresh } from '@/data/useFocusRefresh';
import { useQuery } from '@/data/useQuery';
import { formatDateTime } from '@/i18n/format';
import { useNotifications } from '@/notifications/NotificationsProvider';
import { updateOf } from '@/notifications/registration';
import { spacing } from '@/theme/typography';

const HOUR = 3600000;
/** Quiet hours offered when they are turned on: 22:00 to 07:00. */
const QUIET_START = 22 * 60;
const QUIET_END = 7 * 60;
const MORNING = 7 * 60;

/** Why a test alert did not arrive, by the outcome the server recorded. */
const OUTCOMES: Record<Exclude<NotificationOutcome, 'Delivered'>, string> = {
  Failed: 'mobile.alerts.outcome.failed',
  Gone: 'mobile.alerts.outcome.gone',
  RateLimited: 'mobile.alerts.outcome.rateLimited',
  Skipped: 'mobile.alerts.outcome.skipped',
};

/** The next 07:00 on this phone's clock. */
function nextMorning(now: number): Date {
  const at = new Date(now);
  at.setHours(Math.floor(MORNING / 60), MORNING % 60, 0, 0);
  if (at.getTime() <= now) at.setDate(at.getDate() + 1);
  return at;
}

/**
 * Alerts on this phone: whether it may show them, which cameras and events alert, quiet hours, a pause, and a test
 * alert. Says so when this copy of the app cannot get alerts, or when the home has not turned on the relay that carries them.
 */
export function AlertsScreen() {
  const { t } = useTranslation();
  const client = useClient();
  const alerts = useNotifications();
  const relay = useQuery(useCallback(() => client.getRelayStatus(), [client]));
  const channels = useQuery(useCallback(() => client.listNotificationChannels(), [client]));
  useFocusRefresh(relay.refresh);
  const relayOff = !!relay.data && relay.data.Enabled === false;
  const otherWays = (channels.data?.items ?? []).filter((c) => c.Active).length;

  return (
    <Screen testID="alerts">
      {relayOff ? (
        <Banner
          testID="alerts-relay-off"
          tone="warning"
          title={t('mobile.alerts.relayOff')}
          message={[t('mobile.alerts.relayOffHelp'), otherWays > 0 ? t('mobile.alerts.relayOffChannels', { count: otherWays }) : null].filter(Boolean).join(' ')}
        />
      ) : null}
      <PhoneState />
      {alerts.device ? <DeviceForm key={alerts.device.Id} device={alerts.device} /> : null}
      <Section title={t('mobile.alerts.privacyTitle')}>
        <AppText testID="alerts-privacy" style={styles.note}>
          {t('mobile.alerts.privacy')}
        </AppText>
      </Section>
    </Screen>
  );
}

/** Whether this phone can show alerts, and the way to allow them. */
function PhoneState() {
  const { t } = useTranslation();
  const { permission, state, error, off, enable, retry } = useNotifications();
  const { busy, run } = useAction();
  if (state === 'unavailable') return <Banner testID="alerts-unavailable" tone="warning" title={t('mobile.alerts.unavailable')} message={t('mobile.alerts.unavailableHelp')} />;
  if (permission === 'refused') {
    return (
      <Banner
        testID="alerts-refused"
        tone="warning"
        title={t('mobile.alerts.refused')}
        message={t('mobile.alerts.refusedHelp')}
        actionLabel={t('mobile.alerts.openSettings')}
        onAction={() => void Linking.openSettings().catch(() => undefined)}
      />
    );
  }
  if (permission === 'ask') {
    return (
      <Section title={t('mobile.alerts.title')}>
        <View style={styles.inset}>
          <AppText>{t('mobile.alerts.explain')}</AppText>
          <AppText testID="alerts-before-ask" muted>
            {t('mobile.alerts.beforeAsk')}
          </AppText>
          <Button testID="alerts-enable" icon="notifications-outline" label={t('mobile.alerts.turnOn')} busy={busy} onPress={() => void run(enable)} />
        </View>
      </Section>
    );
  }
  if (permission === 'granted' && off) {
    return (
      <Section title={t('mobile.alerts.title')}>
        <View style={styles.inset}>
          <AppText testID="alerts-off">{t('mobile.alerts.offHere')}</AppText>
          <Button testID="alerts-enable" icon="notifications-outline" label={t('mobile.alerts.turnOn')} busy={busy} onPress={() => void run(enable)} />
        </View>
      </Section>
    );
  }
  if (state === 'failed') return <ErrorBanner error={error} onRetry={() => void retry()} />;
  if (permission === null || state === 'registering' || state === 'idle') return <LoadingState label={t('mobile.alerts.registering')} />;
  return null;
}

/** What alerts this phone, and when. */
function DeviceForm({ device }: { device: NotificationDevice }) {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { cameras } = useHome();
  const { setDevice, disable } = useNotifications();
  const turnOff = useAction();
  const [dialog, ask] = useConfirm();
  const chosenCameras = useQuery(useCallback(() => client.listNotificationDeviceCameras(device.Id), [client, device.Id]));
  const save = useAction();
  const pause = useAction();
  const test = useAction();
  const [motion, setMotion] = useState(device.MotionAlerts);
  const [offline, setOffline] = useState(device.OfflineAlerts);
  const [all, setAll] = useState(device.AllCameras);
  const [picked, setPicked] = useState<Set<string> | null>(null);
  const [quiet, setQuiet] = useState(device.QuietStartMinute !== null && device.QuietEndMinute !== null);
  const [start, setStart] = useState(device.QuietStartMinute ?? QUIET_START);
  const [end, setEnd] = useState(device.QuietEndMinute ?? QUIET_END);
  const [problem, setProblem] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);
  const [result, setResult] = useState<NotificationDelivery | null>(null);
  const chosen = picked ?? new Set((chosenCameras.data?.items ?? []).map((c) => c.CameraId));
  // The clock as of the last change, to tell whether a pause is still on.
  const [now, setNow] = useState(() => Date.now());
  const pausedUntil = device.PausedUntilUtc && new Date(device.PausedUntilUtc).getTime() > now ? device.PausedUntilUtc : null;
  const edit = <T,>(set: (value: T) => void) => (value: T) => {
    set(value);
    setSaved(false);
    setProblem(null);
  };

  const choose = (id: string, on: boolean) => {
    const next = new Set(chosen);
    if (on) next.add(id);
    else next.delete(id);
    edit(setPicked)(next);
  };

  const submit = async () => {
    if (!all && chosen.size === 0) return setProblem(t('mobile.alerts.noneChosen'));
    const done = await save.run(async () => {
      setDevice(
        await client.updateNotificationDevice(device.Id, {
          ...updateOf(device),
          AllCameras: all,
          CameraIds: all ? null : [...chosen],
          MotionAlerts: motion,
          OfflineAlerts: offline,
          QuietStartMinute: quiet ? start : null,
          QuietEndMinute: quiet ? end : null,
        })
      );
    });
    setSaved(done);
  };

  const pauseUntil = (until: Date | null) =>
    void pause.run(async () => {
      setDevice(await client.updateNotificationDevice(device.Id, { ...updateOf(device), PausedUntilUtc: until ? until.toISOString() : null }));
      setNow(Date.now());
    });

  const sendTest = () =>
    void test.run(async () => {
      setResult(null);
      setResult(await client.testNotificationDevice(device.Id));
    });

  return (
    <>
      <Section title={t('mobile.alerts.kinds')}>
        <View style={styles.switches}>
          <SwitchRow testID="alerts-motion" label={t('mobile.alerts.motion')} hint={t('mobile.alerts.motionHelp')} value={motion} onChange={edit(setMotion)} />
          <SwitchRow testID="alerts-offline" label={t('mobile.alerts.offline')} hint={t('mobile.alerts.offlineHelp')} value={offline} onChange={edit(setOffline)} />
        </View>
      </Section>
      <Section title={t('mobile.alerts.cameras')} footer={all ? undefined : t('mobile.alerts.chosenCount', { count: chosen.size })}>
        <View style={styles.switches}>
          <SwitchRow testID="alerts-all-cameras" label={t('mobile.alerts.allCameras')} hint={t('mobile.alerts.allCamerasHelp')} value={all} onChange={edit(setAll)} />
          {all ? null : cameras.map((camera) => <SwitchRow key={camera.Id} testID={'alerts-camera-' + camera.Id} label={camera.Name} value={chosen.has(camera.Id)} onChange={(on) => choose(camera.Id, on)} />)}
        </View>
      </Section>
      <Section title={t('mobile.alerts.quiet')} footer={t('mobile.alerts.quietHelp')}>
        <View style={styles.switches}>
          <SwitchRow testID="alerts-quiet" label={t('mobile.alerts.quietOn')} value={quiet} onChange={edit(setQuiet)} />
        </View>
        {quiet ? (
          <>
            <ClockTimeRow testID="alerts-quiet-start" label={t('mobile.alerts.quietStart')} minute={start} onChange={edit(setStart)} />
            <ClockTimeRow testID="alerts-quiet-end" label={t('mobile.alerts.quietEnd')} minute={end} onChange={edit(setEnd)} />
          </>
        ) : null}
      </Section>
      <View style={styles.actions}>
        {problem ? (
          <AppText testID="alerts-problem" color="danger" accessibilityRole="alert">
            {problem}
          </AppText>
        ) : null}
        <ErrorBanner error={save.error} onDismiss={save.clear} />
        {saved ? <Banner testID="alerts-saved" tone="info" title={t('mobile.alerts.saved')} onDismiss={() => setSaved(false)} dismissLabel={t('common.dismiss')} /> : null}
        <FormActions>
          <Button testID="alerts-save" label={t('common.save')} busy={save.busy} onPress={() => void submit()} />
        </FormActions>
      </View>
      <Section title={t('mobile.alerts.pause')} footer={t('mobile.alerts.pauseHelp')}>
        <View style={styles.inset}>
          <ErrorBanner error={pause.error} onDismiss={pause.clear} />
          {pausedUntil ? (
            <>
              <AppText testID="alerts-paused" accessibilityRole="text">
                {t('mobile.alerts.pausedUntil', { time: formatDateTime(pausedUntil, i18n.language) })}
              </AppText>
              <Button testID="alerts-resume" variant="secondary" label={t('mobile.alerts.resume')} busy={pause.busy} onPress={() => pauseUntil(null)} />
            </>
          ) : (
            <>
              <Button testID="alerts-pause-1" variant="secondary" label={t('mobile.alerts.pauseHours', { count: 1 })} disabled={pause.busy} onPress={() => pauseUntil(new Date(Date.now() + HOUR))} />
              <Button testID="alerts-pause-8" variant="secondary" label={t('mobile.alerts.pauseHours', { count: 8 })} disabled={pause.busy} onPress={() => pauseUntil(new Date(Date.now() + 8 * HOUR))} />
              <Button testID="alerts-pause-morning" variant="secondary" label={t('mobile.alerts.pauseMorning', { time: formatMinute(MORNING, i18n.language) })} disabled={pause.busy} onPress={() => pauseUntil(nextMorning(Date.now()))} />
            </>
          )}
        </View>
      </Section>
      <Section title={t('mobile.alerts.test')} footer={t('mobile.alerts.testHelp')}>
        <View style={styles.inset}>
          <ErrorBanner error={test.error} onDismiss={test.clear} />
          {result ? <TestResult delivery={result} /> : null}
          <Button testID="alerts-test" icon="paper-plane-outline" label={t('mobile.alerts.test')} busy={test.busy} onPress={sendTest} />
        </View>
      </Section>
      <Section title={t('mobile.alerts.turnOff')} footer={t('mobile.alerts.turnOffHelp')}>
        <View style={styles.inset}>
          <ErrorBanner error={turnOff.error} onDismiss={turnOff.clear} />
          <Button
            testID="alerts-disable"
            variant="secondary"
            icon="notifications-off-outline"
            label={t('mobile.alerts.turnOff')}
            busy={turnOff.busy}
            onPress={() =>
              ask({
                title: t('mobile.alerts.turnOffConfirmTitle'),
                message: t('mobile.alerts.turnOffConfirm'),
                confirmLabel: t('mobile.alerts.turnOff'),
                onConfirm: () => void turnOff.run(disable),
              })
            }
          />
        </View>
      </Section>
      {dialog}
    </>
  );
}

/**
 * What happened to the test alert: why it did not arrive in the app language, or, for a reason this app does not know,
 * the outcome and the server's English detail.
 */
function TestResult({ delivery }: { delivery: NotificationDelivery }) {
  const { t, i18n } = useTranslation();
  if (delivery.Outcome === 'Delivered') return <Banner testID="alerts-test-result" tone="info" title={t('mobile.alerts.testSent')} message={t('mobile.alerts.testSentHelp')} />;
  const known = reasonText(delivery.Reason, delivery.ReasonUntilUtc, delivery.StatusCode, (d) => formatDateTime(d, i18n.language));
  const message = known ? t('mobile.alerts.reasons.' + known.key, known.values) : [t(OUTCOMES[delivery.Outcome]), delivery.Error].filter(Boolean).join(' ');
  return <Banner testID="alerts-test-result" tone="warning" title={t('mobile.alerts.testFailed')} message={message} />;
}

const styles = StyleSheet.create({
  inset: { padding: spacing.lg, paddingBottom: spacing.sm, gap: spacing.sm },
  switches: { paddingHorizontal: spacing.lg, paddingTop: spacing.md },
  note: { padding: spacing.lg },
  actions: { marginBottom: spacing.xl, gap: spacing.sm },
});
