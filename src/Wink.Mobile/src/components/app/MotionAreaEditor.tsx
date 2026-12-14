import { useRef, useState } from 'react';
import { Image, StyleSheet, View, type GestureResponderEvent, type LayoutChangeEvent } from 'react-native';
import { useTranslation } from 'react-i18next';
import { MOTION_CELLS, MOTION_COLUMNS, MOTION_ROWS, countZones, paintZones, zoneIndex } from '@dashboard/shared/motionZones';
import { useClient } from '@/auth/AuthContext';
import { AppText, Button } from '@/components/ui';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/typography';

interface Props {
  cameraId: string;
  /** Show a picture of the camera under the grid. Off while the camera has no video. */
  picture: boolean;
  /** One value per cell, true for a watched cell. */
  cells: boolean[];
  onChange: (cells: boolean[]) => void;
  /** True while a finger paints, so that the screen does not scroll under it. */
  onPaintingChange?: (painting: boolean) => void;
  disabled?: boolean;
}

/**
 * The parts of the picture that motion detection watches: a grid over a still picture of the camera. A finger drawn
 * across the grid marks a rectangle of cells, as watched when it starts on an ignored cell and as ignored otherwise.
 * Screen readers reach every cell as a checkbox with its row and column.
 */
export function MotionAreaEditor({ cameraId, picture, cells, onChange, onPaintingChange, disabled }: Props) {
  const { t } = useTranslation();
  const { colors } = useTheme();
  const client = useClient();
  const [width, setWidth] = useState(0);
  const [failed, setFailed] = useState(false);
  // The cells when the finger came down, the cell it came down on, and whether it marks cells as watched.
  const stroke = useRef<{ base: boolean[]; from: number; value: boolean } | null>(null);
  const height = (width * MOTION_ROWS) / MOTION_COLUMNS;
  const cellWidth = width / MOTION_COLUMNS;
  const cellHeight = height / MOTION_ROWS;
  const watched = countZones(cells);

  const cellAt = (event: GestureResponderEvent): number => {
    const { locationX, locationY } = event.nativeEvent;
    const column = Math.min(MOTION_COLUMNS - 1, Math.max(0, Math.floor(locationX / (cellWidth || 1))));
    const row = Math.min(MOTION_ROWS - 1, Math.max(0, Math.floor(locationY / (cellHeight || 1))));
    return zoneIndex(row, column);
  };
  const start = (event: GestureResponderEvent) => {
    const from = cellAt(event);
    stroke.current = { base: cells, from, value: !cells[from] };
    onPaintingChange?.(true);
    onChange(paintZones(cells, from, from, !cells[from]));
  };
  const move = (event: GestureResponderEvent) => {
    const current = stroke.current;
    if (current) onChange(paintZones(current.base, current.from, cellAt(event), current.value));
  };
  const end = () => {
    stroke.current = null;
    onPaintingChange?.(false);
  };
  const toggle = (index: number) => onChange(cells.map((c, i) => (i === index ? !c : c)));

  return (
    <View style={styles.wrap}>
      <View
        testID="motion-grid"
        onLayout={(e: LayoutChangeEvent) => setWidth(e.nativeEvent.layout.width)}
        style={[styles.grid, { height: height || undefined, aspectRatio: MOTION_COLUMNS / MOTION_ROWS, backgroundColor: colors.video, borderColor: colors.border, opacity: disabled ? 0.55 : 1 }]}
        onStartShouldSetResponder={() => !disabled}
        onMoveShouldSetResponder={() => !disabled}
        onResponderTerminationRequest={() => false}
        onResponderGrant={start}
        onResponderMove={move}
        onResponderRelease={end}
        onResponderTerminate={end}
      >
        {/* The layers ignore touches, so that the grid itself gets every touch and its position. */}
        <View pointerEvents="none" style={StyleSheet.absoluteFill}>
          {picture && !failed ? (
            <Image
              testID="motion-picture"
              source={{ uri: client.snapshotUrl(cameraId), headers: { ...client.headers(), Accept: 'image/jpeg' } }}
              onError={() => setFailed(true)}
              style={StyleSheet.absoluteFill}
              resizeMode="cover"
              accessible={false}
            />
          ) : (
            <View style={styles.noPicture}>
              <AppText variant="caption" color="videoText" style={styles.center}>
                {t('mobile.cameraSettings.noPicture')}
              </AppText>
            </View>
          )}
          {cells.map((on, i) => {
            const row = Math.floor(i / MOTION_COLUMNS);
            const column = i % MOTION_COLUMNS;
            return (
              <View
                key={i}
                testID={'motion-cell-' + i}
                accessible
                accessibilityRole="checkbox"
                accessibilityLabel={t('mobile.cameraSettings.cell', { row: row + 1, column: column + 1 })}
                accessibilityState={{ checked: on, disabled: !!disabled }}
                accessibilityActions={[{ name: 'activate' }]}
                onAccessibilityAction={() => (disabled ? undefined : toggle(i))}
                style={[
                  styles.cell,
                  { left: column * cellWidth, top: row * cellHeight, width: cellWidth, height: cellHeight, borderColor: 'rgba(255,255,255,0.35)' },
                  on ? { backgroundColor: 'rgba(135,172,148,0.35)' } : styles.ignored,
                ]}
              />
            );
          })}
        </View>
      </View>
      <AppText testID="motion-count" variant="caption" muted accessibilityLiveRegion="polite">
        {t('mobile.cameraSettings.areaCount', { n: MOTION_CELLS - watched, total: MOTION_CELLS })}
      </AppText>
      <View style={styles.buttons}>
        <Button testID="motion-whole" label={t('mobile.cameraSettings.wholePicture')} icon="scan-outline" variant="secondary" onPress={() => onChange(new Array<boolean>(MOTION_CELLS).fill(true))} disabled={disabled} style={styles.fill} />
        <Button testID="motion-clear" label={t('mobile.cameraSettings.clear')} icon="close-circle-outline" variant="secondary" onPress={() => onChange(new Array<boolean>(MOTION_CELLS).fill(false))} disabled={disabled} style={styles.fill} />
      </View>
    </View>
  );
}

const styles = StyleSheet.create({
  wrap: { gap: spacing.sm, marginBottom: spacing.lg },
  grid: { width: '100%', borderRadius: radius.sm, borderWidth: 1, overflow: 'hidden' },
  noPicture: { position: 'absolute', top: 0, right: 0, bottom: 0, left: 0, alignItems: 'center', justifyContent: 'center', padding: spacing.lg },
  center: { textAlign: 'center' },
  cell: { position: 'absolute', borderWidth: StyleSheet.hairlineWidth },
  // Ignored parts are darkened, so that they differ in brightness and not in color alone.
  ignored: { backgroundColor: 'rgba(0,0,0,0.55)' },
  buttons: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm },
  fill: { flexGrow: 1 },
});
