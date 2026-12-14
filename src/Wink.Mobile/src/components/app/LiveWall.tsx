import { useEffect, useState } from 'react';
import { Modal, Pressable, StatusBar, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { SafeAreaView } from 'react-native-safe-area-context';
import type { Camera } from '@dashboard/shared/types';
import { AppText, IconButton } from '@/components/ui';
import { MODAL_ORIENTATIONS } from '@/components/ui/modalOrientations';
import { LiveVideo } from '@/components/video/LiveVideo';
import { VideoMessage } from '@/components/video/VideoFrame';
import { PREF_KEYS, readPref, writePref } from '@/storage/session';
import { useTheme } from '@/theme/ThemeContext';
import { MIN_TOUCH, radius, spacing } from '@/theme/typography';

/** Most videos that play at once. Phones have few hardware decoders. */
export const WALL_MAX = 6;
const MAX_SIDE = 3;
/** Seconds between pages, as on the web dashboard. 0 is off. */
export const ROTATE_SECONDS = [0, 5, 10, 15, 30, 60, 120, 180, 300];
const HIDE_MS = 3000;

/** Rows and columns from 1 to 3, with no more videos than the phone plays at once. Changing one can lower the other. */
export function fitGrid(rows: number, columns: number, changed: 'rows' | 'columns'): { rows: number; columns: number } {
  const r = Math.max(1, Math.min(MAX_SIDE, rows));
  const c = Math.max(1, Math.min(MAX_SIDE, columns));
  if (r * c <= WALL_MAX) return { rows: r, columns: c };
  return changed === 'rows' ? { rows: r, columns: Math.floor(WALL_MAX / r) } : { rows: Math.floor(WALL_MAX / c), columns: c };
}

/** The next page while the pages turn by themselves, from the first again after the last. */
export function nextPage(page: number, pages: number): number {
  return pages < 2 ? 0 : (Math.min(page, pages - 1) + 1) % pages;
}

/**
 * Only the cameras, on the whole screen, a chosen number of rows and columns at a time. The pages can turn by themselves.
 * A tap shows the controls, which hide again after a moment.
 */
export function LiveWall({ cameras, onExit }: { cameras: Camera[]; onExit: () => void }) {
  const { t } = useTranslation();
  const { colors } = useTheme();
  const [grid, setGrid] = useState({ rows: 2, columns: 1 });
  const [rotate, setRotate] = useState(0);
  const [page, setPage] = useState(0);
  const [controls, setControls] = useState(true);
  const [touched, setTouched] = useState(0);

  useEffect(() => {
    void Promise.all([readPref(PREF_KEYS.wallRows), readPref(PREF_KEYS.wallColumns), readPref(PREF_KEYS.wallRotate)]).then(([r, c, s]) => {
      if (r && c) setGrid(fitGrid(Number(r) || 2, Number(c) || 1, 'rows'));
      if (s && ROTATE_SECONDS.includes(Number(s))) setRotate(Number(s));
    });
  }, []);

  const size = grid.rows * grid.columns;
  const pages = Math.max(1, Math.ceil(cameras.length / size));
  const shown = Math.min(page, pages - 1);
  const onPage = cameras.slice(shown * size, shown * size + size);

  // The controls hide a moment after the last touch.
  useEffect(() => {
    if (!controls) return undefined;
    const timer = setTimeout(() => setControls(false), HIDE_MS);
    return () => clearTimeout(timer);
  }, [controls, touched]);

  useEffect(() => {
    if (!rotate) return undefined;
    const timer = setInterval(() => setPage((p) => nextPage(p, pages)), rotate * 1000);
    return () => clearInterval(timer);
  }, [rotate, pages]);

  const touch = () => {
    setControls(true);
    setTouched((n) => n + 1);
  };
  const change = (rows: number, columns: number, changed: 'rows' | 'columns') => {
    const next = fitGrid(rows, columns, changed);
    setGrid(next);
    setPage(0);
    void writePref(PREF_KEYS.wallRows, String(next.rows));
    void writePref(PREF_KEYS.wallColumns, String(next.columns));
    touch();
  };
  const cycleRotate = () => {
    const next = ROTATE_SECONDS[(ROTATE_SECONDS.indexOf(rotate) + 1) % ROTATE_SECONDS.length];
    setRotate(next);
    void writePref(PREF_KEYS.wallRotate, String(next));
    touch();
  };
  const rotateLabel = rotate ? t('mobile.live.seconds', { n: rotate }) : t('live.rotateOff');

  return (
    <Modal visible animationType="fade" supportedOrientations={MODAL_ORIENTATIONS} onRequestClose={onExit} statusBarTranslucent>
      <StatusBar hidden />
      <View testID="live-wall" style={[styles.fill, { backgroundColor: colors.video }]}>
        <Pressable testID="live-wall-grid" accessibilityLabel={t('mobile.live.wallControls')} accessibilityRole="button" onPress={touch} style={styles.fill}>
          {Array.from({ length: grid.rows }, (_, r) => (
            <View key={r} style={styles.row}>
              {Array.from({ length: grid.columns }, (_, c) => {
                const camera = onPage[r * grid.columns + c];
                return (
                  <View key={c} style={styles.cell}>
                    {camera ? (
                      <View testID="live-wall-tile" style={styles.fill} pointerEvents="none">
                        {camera.Status === 'Online' ? <LiveVideo key={camera.Id} cameraId={camera.Id} quality="low" label={t('live.videoOf', { name: camera.Name })} /> : <VideoMessage icon="videocam-off-outline" text={t('mobile.cameraStatus.' + camera.Status)} />}
                        <View style={styles.name}>
                          <AppText variant="caption" color="videoText" numberOfLines={1}>
                            {camera.Name}
                          </AppText>
                        </View>
                      </View>
                    ) : null}
                  </View>
                );
              })}
            </View>
          ))}
        </Pressable>
        {controls ? (
          <SafeAreaView edges={['top', 'left', 'right']} style={styles.controls} pointerEvents="box-none">
            <View style={[styles.bar, { backgroundColor: colors.surface }]}>
              <Stepper testID="wall-rows" label={t('live.rows')} value={grid.rows} onChange={(n) => change(n, grid.columns, 'rows')} />
              <Stepper testID="wall-columns" label={t('live.columns')} value={grid.columns} onChange={(n) => change(grid.rows, n, 'columns')} />
              <Pressable testID="wall-rotate" accessibilityRole="button" accessibilityLabel={t('live.rotate') + ', ' + rotateLabel} onPress={cycleRotate} style={styles.rotate}>
                <AppText variant="caption" muted>
                  {t('live.rotate')}
                </AppText>
                <AppText variant="label">{rotateLabel}</AppText>
              </Pressable>
              {pages > 1 ? (
                <View style={styles.pager}>
                  <IconButton testID="wall-previous" icon="chevron-back" label={t('mobile.live.previousPage')} onPress={() => (setPage((shown - 1 + pages) % pages), touch())} />
                  <AppText testID="wall-page" variant="label">
                    {t('mobile.live.page', { page: shown + 1, pages })}
                  </AppText>
                  <IconButton testID="wall-next" icon="chevron-forward" label={t('mobile.live.nextPage')} onPress={() => (setPage(nextPage(shown, pages)), touch())} />
                </View>
              ) : null}
              <IconButton testID="wall-exit" icon="contract-outline" label={t('live.exitFullScreen')} onPress={onExit} />
            </View>
          </SafeAreaView>
        ) : null}
      </View>
    </Modal>
  );
}

/** A number from 1 to 3 with buttons for one less and one more. */
function Stepper({ label, value, onChange, testID }: { label: string; value: number; onChange: (value: number) => void; testID: string }) {
  return (
    <View style={styles.stepper} accessible={false}>
      <AppText variant="caption" muted>
        {label}
      </AppText>
      <View style={styles.stepRow}>
        <IconButton testID={testID + '-less'} icon="remove-circle-outline" label={label + ' −'} onPress={() => onChange(value - 1)} disabled={value <= 1} />
        <AppText testID={testID + '-value'} variant="label">
          {value}
        </AppText>
        <IconButton testID={testID + '-more'} icon="add-circle-outline" label={label + ' +'} onPress={() => onChange(value + 1)} disabled={value >= MAX_SIDE} />
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  fill: { flex: 1 },
  row: { flex: 1, flexDirection: 'row' },
  cell: { flex: 1, padding: 1 },
  name: { position: 'absolute', left: spacing.xs, bottom: spacing.xs, paddingHorizontal: spacing.sm, paddingVertical: 2, borderRadius: radius.sm, backgroundColor: 'rgba(0,0,0,0.55)', maxWidth: '90%' },
  controls: { position: 'absolute', top: 0, left: 0, right: 0, alignItems: 'center' },
  bar: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', justifyContent: 'center', gap: spacing.md, margin: spacing.sm, paddingHorizontal: spacing.md, paddingVertical: spacing.xs, borderRadius: radius.md },
  stepper: { alignItems: 'center' },
  stepRow: { flexDirection: 'row', alignItems: 'center' },
  rotate: { alignItems: 'center', justifyContent: 'center', minHeight: MIN_TOUCH, minWidth: MIN_TOUCH, paddingHorizontal: spacing.sm },
  pager: { flexDirection: 'row', alignItems: 'center' },
});
