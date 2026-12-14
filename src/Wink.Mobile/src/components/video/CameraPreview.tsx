import { useCallback, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { CameraSignIn } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { describeError } from '@/data/errors';
import { useQuery } from '@/data/useQuery';
import { LivePlayer } from './LiveVideo';
import { VideoMessage } from './VideoFrame';

/**
 * Live video of a camera that is not set up yet, signed in with the details typed so far, so that the person can tell which
 * camera it is. Nothing is stored. A new `attempt` tries again with the details of that moment.
 */
export function CameraPreview({ cameraId, details, attempt, label }: { cameraId: string; details: CameraSignIn; attempt: number; label: string }) {
  const { t } = useTranslation();
  const client = useClient();
  const [stopped, setStopped] = useState(false);
  // Only a new attempt asks again: typing in the fields does not.
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const loader = useCallback(() => client.previewCamera(cameraId, details), [client, cameraId, attempt]);
  const { data, error, loading } = useQuery(loader);
  if (loading) return <VideoMessage busy text={t('live.connecting')} />;
  if (error) return <VideoMessage icon="alert-circle-outline" text={details.Password ? describeError(t, error) : t('cameras.previewHint')} />;
  if (!data || stopped) return <VideoMessage icon="videocam-off-outline" text={t('cameras.previewStopped')} />;
  return <LivePlayer key={data.Url} url={client.mediaUrl(data)} label={label} controls={false} onFail={() => setStopped(true)} />;
}
