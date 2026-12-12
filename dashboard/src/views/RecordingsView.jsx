import { useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatBytes, formatDateTime, formatDuration } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import Modal from '../components/Modal';
import StatusBadge from '../components/StatusBadge';
import { RecordingPlayer } from '../components/VideoPlayer';
import useCameras from '../hooks/useCameras';
import { describeError } from '../utils/errors';

/** Recorded video: find, play, protect, and delete. */
function RecordingsView() {
  const { t, locale } = useLocale();
  const { apiClient, can } = useAuth();
  const { notify } = useToast();
  const { cameras, nameOf } = useCameras();
  const [playing, setPlaying] = useState(null);
  const [version, setVersion] = useState(0);
  const name = (r) => nameOf(r.CameraId) + ', ' + formatDateTime(r.StartUtc, locale, { dateStyle: 'short', timeStyle: 'medium' });

  const protect = async (row) => {
    try {
      await apiClient.protectRecording(row.Id, !row.IsProtected);
      notify('success', row.IsProtected ? 'recordings.unprotected' : 'recordings.protected');
      setVersion((v) => v + 1);
    } catch (err) {
      notify('error', 'form.failed', {}, describeError(t, err));
    }
  };

  const yesNo = [
    { value: 'true', label: t('common.yes') },
    { value: 'false', label: t('common.no') }
  ];

  return (
    <ResourceView
      collection="recordings"
      title={t('nav.recordings')}
      summary={t('recordings.summary')}
      resource="Recording"
      operations={{ remove: 'Delete' }}
      searchable={false}
      version={version}
      nameOf={name}
      onOpen={setPlaying}
      deleteMessage={t('recordings.deleteHelp')}
      filters={[
        { name: 'cameraId', label: t('cameras.camera'), options: cameras.map((c) => ({ value: c.Id, label: c.Name })) },
        { name: 'hasMotion', label: t('enums.eventType.Motion'), options: yesNo },
        { name: 'isProtected', label: t('recordings.isProtected'), options: yesNo },
        { name: 'fromUtc', label: t('filters.from'), type: 'datetime' },
        { name: 'toUtc', label: t('filters.to'), type: 'datetime' }
      ]}
      columns={[
        { key: 'StartUtc', label: t('recordings.start'), pinned: true, nowrap: true, render: (r) => formatDateTime(r.StartUtc, locale, { dateStyle: 'medium', timeStyle: 'medium' }) },
        { key: 'CameraId', label: t('cameras.camera'), pinned: true, render: (r) => nameOf(r.CameraId) },
        { key: 'DurationMs', label: t('recordings.length'), align: 'right', nowrap: true, render: (r) => formatDuration(r.DurationMs, locale) },
        { key: 'SizeBytes', label: t('recordings.size'), align: 'right', nowrap: true, render: (r) => formatBytes(r.SizeBytes, locale) },
        { key: 'HasMotion', label: t('enums.eventType.Motion'), render: (r) => <StatusBadge kind="bool" value={r.HasMotion} tone={r.HasMotion ? 'warning' : 'neutral'} /> },
        { key: 'IsProtected', label: t('recordings.isProtected'), render: (r) => <StatusBadge kind="bool" value={r.IsProtected} /> }
      ]}
      extraActions={(r) => [
        { id: 'play', label: t('recordings.play'), icon: 'play', onClick: () => setPlaying(r) },
        { id: 'protect', label: r.IsProtected ? t('recordings.unprotect') : t('recordings.protect'), icon: 'lock', hidden: !can('Recording', 'Update', r.CameraId), onClick: () => protect(r) }
      ]}
    >
      <Modal open={!!playing} onClose={() => setPlaying(null)} title={playing ? nameOf(playing.CameraId) : ''} subtitle={playing && formatDateTime(playing.StartUtc, locale)} size="xl">
        {playing ? <RecordingPlayer recordingId={playing.Id} label={name(playing)} /> : null}
      </Modal>
    </ResourceView>
  );
}

export default RecordingsView;
