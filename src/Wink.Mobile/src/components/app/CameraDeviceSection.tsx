import { useCallback, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { Camera, CameraDevice, CameraInterface } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { AppText, Banner, Button, KeyValueRow, LoadingState, Section, StatusBadge, TextField } from '@/components/ui';
import type { StatusTone } from '@/components/ui/StatusBadge';
import { describeError } from '@/data/errors';
import { useAction } from '@/data/useAction';
import { useQuery } from '@/data/useQuery';
import { formatTime } from '@/i18n/format';
import { spacing } from '@/theme/typography';

/** The time zone of this phone, offered when the household has none yet. */
function phoneZone(): string {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC';
  } catch {
    return 'UTC';
  }
}

/** A clock time without a zone, as the camera writes it, shown in the reader's way. */
function clockText(value: string | null, language: string): string | null {
  if (!value) return null;
  return new Intl.DateTimeFormat(language, { dateStyle: 'medium', timeStyle: 'medium', timeZone: 'UTC' }).format(new Date(value + 'Z'));
}

function stateOf(face: CameraInterface): { key: string; tone: StatusTone } {
  if (face.NeedsSignIn) return { key: 'signIn', tone: 'warning' };
  if (!face.Answered) return { key: 'none', tone: 'neutral' };
  return { key: 'works', tone: 'success' };
}

/**
 * The camera itself, asked now: what it is, how Wink talks to it, the text it writes on its picture, and its clock.
 * The same reading and changes as the camera page of the dashboard.
 */
export function CameraDeviceSection({ camera }: { camera: Camera }) {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { data: device, error, loading, reload, setData } = useQuery<CameraDevice>(useCallback(() => client.getCameraDevice(camera.Id), [client, camera.Id]));
  const action = useAction();
  const [label, setLabel] = useState<string | null>(null);
  const [done, setDone] = useState<string | null>(null);

  const saveLabel = (text: string) =>
    action.run(async () => {
      setData(await client.changeCameraDevice(camera.Id, { Label: text }));
      setLabel(null);
      setDone(t('cameras.device.labelSaved'));
    });
  const setClock = () =>
    action.run(async () => {
      setData(await client.changeCameraDevice(camera.Id, { SetClock: true }));
      setDone(t('cameras.device.clockSet'));
    });
  const setAll = (zone: string) =>
    action.run(async () => {
      const results = await client.setCameraClocks(zone);
      const failed = results.filter((r) => !r.Success);
      setDone(failed.length ? t('cameras.device.someClocks', { count: failed.length, names: failed.map((r) => r.CameraName).join(', ') }) : t('cameras.device.allClocks', { count: results.length }));
      void reload();
    });

  if (!device) {
    return (
      <Section title={t('cameras.device.title')}>
        {error ? <Banner tone="danger" title={describeError(t, error)} actionLabel={t('common.retry')} onAction={() => void reload()} /> : <LoadingState label={t('cameras.device.asking')} />}
      </Section>
    );
  }

  const needsSignIn = device.Interfaces.some((i) => i.NeedsSignIn);
  const zone = device.TimeZone ?? phoneZone();
  return (
    <>
      <Section title={t('cameras.device.title')}>
        {device.Message ? <Banner tone="warning" title={device.Message} /> : null}
        {action.error ? <Banner tone="danger" title={describeError(t, action.error)} /> : done ? <Banner tone="info" title={done} /> : null}
        <KeyValueRow label={t('cameras.device.maker')} value={[device.Manufacturer, device.Model].filter(Boolean).join(' ')} />
        <KeyValueRow label={t('cameras.device.deviceName')} value={device.DeviceName} />
        <KeyValueRow label={t('mobile.camera.firmware')} value={device.FirmwareVersion} />
        <KeyValueRow label={t('cameras.serial')} value={device.SerialNumber} mono />
        <KeyValueRow label={t('cameras.device.hardware')} value={device.HardwareId} />
        <KeyValueRow label={t('cameras.device.mac')} value={device.MacAddress} mono />
        <KeyValueRow label={t('cameras.device.services')} value={device.OnvifServices.join(', ')} />
        {device.Interfaces.map((face) => {
          const state = stateOf(face);
          const can = [face.CanSetLabel ? t('cameras.device.canLabel') : null, face.CanSetClock ? t('cameras.device.canClock') : null].filter(Boolean).join(', ');
          return (
            <KeyValueRow key={face.Name} label={face.Name} testID={'device-interface-' + face.Name}>
              <View style={styles.badge}>
                <StatusBadge label={t('cameras.device.state.' + state.key)} tone={state.tone} />
              </View>
              {state.key === 'works' && can ? <AppText variant="caption" muted>{can}</AppText> : null}
              {state.key !== 'works' && face.Message ? <AppText variant="caption" muted>{face.Message}</AppText> : null}
            </KeyValueRow>
          );
        })}
        {needsSignIn ? <AppText variant="caption" muted style={styles.note}>{t('cameras.device.signInHelp')}</AppText> : null}
        <AppText variant="caption" muted style={styles.note}>
          {t('cameras.device.readAt', { time: formatTime(device.ReadUtc, i18n.language) })}
        </AppText>
        <View style={styles.buttons}>
          <Button testID="device-reload" label={t('cameras.device.askAgain')} icon="refresh" variant="ghost" onPress={() => void reload()} busy={loading} />
        </View>
      </Section>

      <Section title={t('cameras.device.label')}>
        <AppText variant="caption" muted style={styles.note}>{t('cameras.device.labelHelp')}</AppText>
        {label !== null ? (
          <View style={styles.form}>
            <TextField testID="device-label-input" label={t('cameras.device.label')} value={label} onChangeText={setLabel} maxLength={64} autoFocus />
            <View style={styles.buttons}>
              <Button testID="device-label-save" label={t('common.save')} onPress={() => void saveLabel(label)} busy={action.busy} />
              <Button label={t('common.cancel')} variant="ghost" onPress={() => setLabel(null)} disabled={action.busy} />
            </View>
          </View>
        ) : (
          <>
            <KeyValueRow label={t('cameras.device.label')} value={device.Label ?? t('cameras.device.labelUnknown')} mono testID="device-label" />
            {device.LabelInterface ? (
              <View style={styles.buttons}>
                <Button testID="device-label-edit" label={t('form.edit')} icon="create-outline" variant="secondary" onPress={() => setLabel(device.Label ?? '')} />
                {device.Label !== camera.Name ? <Button testID="device-label-name" label={t('cameras.device.useName', { name: camera.Name })} variant="ghost" onPress={() => void saveLabel(camera.Name)} busy={action.busy} /> : null}
              </View>
            ) : (
              <AppText variant="caption" muted style={styles.note}>{t(needsSignIn ? 'cameras.device.labelNeedsSignIn' : 'cameras.device.labelCannot')}</AppText>
            )}
          </>
        )}
      </Section>

      <Section title={t('cameras.device.clock')}>
        <KeyValueRow label={t('cameras.device.cameraTime')} testID="device-time">
          <AppText selectable>{clockText(device.CameraTime, i18n.language) ?? '-'}</AppText>
          {device.ClockCorrect === true ? <StatusBadge label={t('cameras.device.correct')} tone="success" /> : null}
          {device.ClockCorrect === false ? <StatusBadge label={t('cameras.device.wrong')} tone="danger" /> : null}
        </KeyValueRow>
        <KeyValueRow label={t('cameras.device.cameraZone')} value={device.ClockTimeZone ? device.ClockTimeZone + (device.ClockMode ? ' (' + t(device.ClockMode === 'NTP' ? 'cameras.device.ntp' : 'cameras.device.manual') + ')' : '') : null} />
        <KeyValueRow label={t('cameras.device.householdZone')} value={device.TimeZone ?? t('cameras.device.noZone')} />
        {!device.ClockInterface ? <AppText variant="caption" muted style={styles.note}>{t(needsSignIn ? 'cameras.device.clockNeedsSignIn' : 'cameras.device.clockCannot')}</AppText> : null}
        <View style={styles.buttons}>
          {device.TimeZone && device.ClockInterface && device.ClockCorrect !== true ? (
            <Button testID="device-set-clock" label={t('cameras.device.setClock', { zone: device.TimeZone })} icon="time-outline" onPress={() => void setClock()} busy={action.busy} />
          ) : null}
          <Button testID="device-set-all" label={t('cameras.device.setAll') + ' (' + zone + ')'} variant="secondary" onPress={() => void setAll(zone)} busy={action.busy} />
        </View>
        <AppText variant="caption" muted style={styles.note}>{t('cameras.device.setAllHelp')}</AppText>
      </Section>
    </>
  );
}

const styles = StyleSheet.create({
  badge: { flexDirection: 'row', marginBottom: spacing.xs },
  note: { paddingHorizontal: spacing.lg, paddingVertical: spacing.xs },
  buttons: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm, paddingHorizontal: spacing.lg, paddingVertical: spacing.sm },
  form: { paddingHorizontal: spacing.lg, paddingTop: spacing.sm },
});
