import { useTranslation } from 'react-i18next';
import type { CameraEventType, CameraStatus, ClipStatus } from '@dashboard/shared/types';
import { StatusBadge, type IconName, type StatusTone } from '@/components/ui';

const CAMERA_TONES: Record<CameraStatus, StatusTone> = { Online: 'success', Offline: 'danger', NeedsSignIn: 'warning', Unknown: 'neutral', Disabled: 'neutral' };
const CLIP_TONES: Record<ClipStatus, StatusTone> = { Ready: 'success', Processing: 'info', Failed: 'danger' };

/** Icon and color name of each kind of event. */
export const EVENT_ICONS: Record<CameraEventType, { icon: IconName; color: 'warning' | 'danger' | 'success' | 'info' }> = {
  Motion: { icon: 'walk-outline', color: 'warning' },
  CameraOffline: { icon: 'cloud-offline-outline', color: 'danger' },
  CameraOnline: { icon: 'checkmark-circle-outline', color: 'success' },
  CameraDiscovered: { icon: 'add-circle-outline', color: 'info' },
};

export function CameraBadge({ status }: { status: CameraStatus }) {
  const { t } = useTranslation();
  return <StatusBadge tone={CAMERA_TONES[status] ?? 'neutral'} label={t('mobile.cameraStatus.' + status)} />;
}

export function ClipBadge({ status }: { status: ClipStatus }) {
  const { t } = useTranslation();
  return <StatusBadge tone={CLIP_TONES[status]} label={t('mobile.clipStatus.' + status)} />;
}
