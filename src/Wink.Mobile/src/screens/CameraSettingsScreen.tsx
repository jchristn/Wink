import { router, Stack } from 'expo-router';
import { useCallback, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { countZones, formatZones, parseZones, stillRetentionChoices } from '@dashboard/shared/motionZones';
import type { Camera, RecordingMode } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { MotionAreaEditor } from '@/components/app/MotionAreaEditor';
import { AppText, Banner, Button, EmptyState, ErrorState, FormActions, IconButton, LoadingState, Screen, Section, SegmentedControl, SelectField, SwitchRow } from '@/components/ui';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { useAction } from '@/data/useAction';
import { useQuery } from '@/data/useQuery';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/typography';

const MODES: RecordingMode[] = ['Continuous', 'Motion', 'Off'];
const STEP = 5;

/** How a camera records and notices motion: on or off, sensitivity, the parts of the picture to watch, and how long it keeps video without motion. */
export function CameraSettingsScreen({ id }: { id: string }) {
  const { t } = useTranslation();
  const { cameras, loading, error, reload } = useHome();
  const camera = cameras.find((c) => c.Id === id);
  if (!camera) {
    return (
      <Screen>
        <Stack.Screen options={{ title: t('cameras.settings') }} />
        {loading ? <LoadingState label={t('common.loading')} /> : error ? <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={() => void reload()} /> : <EmptyState icon="videocam-off-outline" title={t('errors.notFound')} />}
      </Screen>
    );
  }
  // Keyed, so that a refresh of the camera list does not overwrite what is being changed.
  return <Form key={camera.Id} camera={camera} />;
}

function Form({ camera }: { camera: Camera }) {
  const { t } = useTranslation();
  const { colors } = useTheme();
  const client = useClient();
  const { refresh } = useHome();
  const { busy, error, run, clear } = useAction();
  const { data: info } = useQuery(useCallback(() => client.getServerInfo(), [client]));
  const [mode, setMode] = useState<RecordingMode>(camera.RecordingMode);
  const [motion, setMotion] = useState(camera.MotionEnabled || camera.RecordingMode === 'Motion');
  const [sensitivity, setSensitivity] = useState(camera.MotionSensitivity ?? 50);
  const [cells, setCells] = useState(() => parseZones(camera.MotionZones));
  const [still, setStill] = useState<number | null>(camera.StillRetentionHours ?? null);
  const [painting, setPainting] = useState(false);
  const [areaError, setAreaError] = useState<string | null>(null);
  const watching = motion || mode === 'Motion';
  const retention = info?.RecordingRetentionHours ?? null;
  // Whole days from two on, as on the Server screen.
  const span = (hours: number) => (hours >= 48 && hours % 24 === 0 ? t('mobile.server.days', { n: hours / 24 }) : t('mobile.server.hours', { n: hours }));
  const stillLabel = (hours: number | null) => (hours === null ? t('mobile.cameraSettings.stillAll') : hours === 0 ? t('mobile.cameraSettings.stillNone') : t('mobile.cameraSettings.stillHours', { time: span(hours) }));
  const choices = stillRetentionChoices(retention, still).map((h) => ({ value: h === null ? 'all' : String(h), label: stillLabel(h) }));
  const nudge = (by: number) => setSensitivity((s) => Math.min(100, Math.max(1, s + by)));

  const save = async () => {
    if (watching && countZones(cells) < 1) return setAreaError(t('mobile.cameraSettings.areaEmpty'));
    const done = await run(async () => {
      await client.update<Camera>('cameras', camera.Id, {
        ...camera,
        Password: null,
        RecordingMode: mode,
        MotionEnabled: watching,
        MotionSensitivity: sensitivity,
        MotionZones: countZones(cells) < 1 ? camera.MotionZones ?? null : formatZones(cells),
        StillRetentionHours: still,
      });
      await refresh();
    });
    if (done) router.back();
  };

  return (
    <Screen
      testID="camera-settings"
      scrollEnabled={!painting}
      footer={
        <FormActions>
          <Button label={t('common.cancel')} variant="ghost" onPress={() => router.back()} />
          <Button testID="camera-settings-save" label={t('common.save')} onPress={() => void save()} busy={busy} />
        </FormActions>
      }
    >
      <Stack.Screen options={{ title: t('cameras.settings') }} />
      <View style={styles.body}>
        <ErrorBanner error={error} onDismiss={clear} />
        <AppText variant="label" style={styles.label}>
          {t('cameras.recordingMode')}
        </AppText>
        <SegmentedControl
          label={t('cameras.recordingMode')}
          value={mode}
          onChange={(value) => {
            setMode(value);
            if (value === 'Motion') setMotion(true);
          }}
          options={MODES.map((m) => ({ value: m, label: t('enums.recordingMode.' + m), testID: 'camera-mode-' + m }))}
        />
        <SwitchRow testID="camera-motion" label={t('cameras.motion')} hint={mode === 'Motion' ? t('mobile.cameraSettings.motionNeeded') : t('mobile.cameraSettings.motionHelp')} value={watching} onChange={setMotion} disabled={busy || mode === 'Motion'} />
      </View>
      {watching ? (
        <>
          <Section title={t('cameras.sensitivity')} footer={t('mobile.cameraSettings.sensitivityHelp')}>
            <View style={styles.stepper}>
              <IconButton testID="sensitivity-down" icon="remove" label={t('mobile.cameraSettings.lower')} onPress={() => nudge(-STEP)} disabled={busy || sensitivity <= 1} />
              <View
                testID="sensitivity"
                accessible
                accessibilityRole="adjustable"
                accessibilityLabel={t('cameras.sensitivity')}
                accessibilityValue={{ min: 1, max: 100, now: sensitivity, text: t('mobile.cameraSettings.sensitivityValue', { n: sensitivity }) }}
                accessibilityActions={[{ name: 'increment' }, { name: 'decrement' }]}
                onAccessibilityAction={(e) => nudge(e.nativeEvent.actionName === 'increment' ? STEP : -STEP)}
                style={styles.meter}
              >
                <AppText variant="heading">{t('mobile.cameraSettings.sensitivityValue', { n: sensitivity })}</AppText>
                <View style={[styles.track, { backgroundColor: colors.track }]}>
                  <View style={[styles.fillTrack, { width: `${sensitivity}%`, backgroundColor: colors.primary }]} />
                </View>
              </View>
              <IconButton testID="sensitivity-up" icon="add" label={t('mobile.cameraSettings.higher')} onPress={() => nudge(STEP)} disabled={busy || sensitivity >= 100} />
            </View>
          </Section>
          <Section title={t('mobile.cameraSettings.area')} footer={t('mobile.cameraSettings.areaHelp')}>
            <View style={styles.inset}>
              <MotionAreaEditor
                cameraId={camera.Id}
                picture={camera.Active && camera.Status === 'Online'}
                cells={cells}
                onChange={(next) => {
                  setCells(next);
                  setAreaError(null);
                }}
                onPaintingChange={setPainting}
                disabled={busy}
              />
              {areaError ? (
                <AppText testID="motion-area-error" color="danger" accessibilityRole="alert">
                  {areaError}
                </AppText>
              ) : null}
            </View>
          </Section>
        </>
      ) : null}
      {mode === 'Off' ? null : (
        <Section title={t('mobile.cameraSettings.stillTitle')}>
          <View style={styles.inset}>
            <SelectField
              testID="camera-still"
              label={t('mobile.cameraSettings.stillTitle')}
              compact
              value={still === null ? 'all' : String(still)}
              options={choices}
              onChange={(value) => setStill(value === 'all' ? null : Number(value))}
              closeLabel={t('common.close')}
              disabled={busy}
              hint={retention ? t('mobile.cameraSettings.stillHelp', { time: span(retention) }) : null}
            />
            {still !== null && !watching ? <Banner tone="warning" title={t('mobile.cameraSettings.stillNeedsMotion')} /> : null}
          </View>
        </Section>
      )}
    </Screen>
  );
}

const styles = StyleSheet.create({
  body: { paddingHorizontal: spacing.lg },
  label: { marginBottom: spacing.sm },
  inset: { paddingHorizontal: spacing.lg, paddingTop: spacing.md, gap: spacing.sm },
  stepper: { flexDirection: 'row', alignItems: 'center', gap: spacing.sm, paddingHorizontal: spacing.md, paddingVertical: spacing.sm },
  meter: { flex: 1, gap: spacing.xs, alignItems: 'center' },
  track: { alignSelf: 'stretch', height: 6, borderRadius: radius.pill, overflow: 'hidden' },
  fillTrack: { height: '100%', borderRadius: radius.pill },
});
