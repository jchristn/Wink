import { useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useLocale } from '../i18n';
import { formatRelativeTime } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import CameraModal, { NEW_CAMERA } from '../components/CameraModal';
import StatusBadge from '../components/StatusBadge';

/** Camera list with add, edit, duplicate, and delete. */
function CamerasView() {
  const { t, locale } = useLocale();
  const { can, canTenantWide } = useAuth();
  const navigate = useNavigate();
  const [search, setSearch] = useSearchParams();
  const [camera, setCamera] = useState(null);
  const [version, setVersion] = useState(0);
  const [viewed, setViewed] = useState(null);
  const canCreate = canTenantWide('Camera', 'Create');

  useEffect(() => {
    if (search.get('add') !== '1') return;
    if (canCreate) setCamera({ ...NEW_CAMERA });
    setSearch(new URLSearchParams(), { replace: true });
  }, [search, setSearch, canCreate]);

  const open = (row) => (can('Camera', 'Update', row.Id) ? setCamera(row) : setViewed(row));
  useEffect(() => {
    // A person who may only watch is taken to the live page instead of a form that cannot be saved.
    if (viewed) navigate('/dashboard/live');
  }, [viewed, navigate]);

  return (
    <ResourceView
      collection="cameras"
      title={t('nav.cameras')}
      summary={t('cameras.summary')}
      resource="Camera"
      operations={{ create: canCreate ? 'Create' : null, update: 'Update', remove: 'Delete' }}
      refreshMs={15000}
      version={version}
      onOpen={open}
      onCreate={() => setCamera({ ...NEW_CAMERA })}
      onDuplicate={(row) => setCamera({ ...row, Id: null, HasPassword: false, Name: t('form.copyOf', { name: row.Name }) })}
      deleteMessage={t('cameras.deleteHelp')}
      filters={[
        { name: 'status', label: t('cameras.status'), options: ['Online', 'Offline', 'Unknown', 'Disabled'].map((s) => ({ value: s, label: t('enums.cameraStatus.' + s) })) }
      ]}
      columns={[
        { key: 'Name', label: t('form.name'), pinned: true, render: (c) => <strong>{c.Name}</strong> },
        { key: 'Status', label: t('cameras.status'), pinned: true, render: (c) => <span title={c.StatusMessage || undefined}><StatusBadge kind="camera" value={c.Status} /></span> },
        { key: 'Location', label: t('cameras.location') },
        { key: 'Hostname', label: t('cameras.address'), mono: true },
        { key: 'RecordingMode', label: t('cameras.recordingMode'), render: (c) => t('enums.recordingMode.' + c.RecordingMode) },
        { key: 'RetentionDays', label: t('cameras.retentionDays'), align: 'right', defaultHidden: true },
        { key: 'Model', label: t('cameras.model'), render: (c) => [c.Manufacturer, c.Model].filter(Boolean).join(' ') },
        { key: 'LastSeenUtc', label: t('cameras.lastSeen'), nowrap: true, render: (c) => (c.LastSeenUtc ? formatRelativeTime(c.LastSeenUtc, locale) : t('common.never')) }
      ]}
      extraActions={(c) => [
        { id: 'events', label: t('nav.events'), icon: 'activity', hidden: !can('Event', 'Read', c.Id), onClick: () => navigate('/dashboard/events?cameraId=' + c.Id) },
        { id: 'recordings', label: t('nav.recordings'), icon: 'film', hidden: !can('Recording', 'Read', c.Id), onClick: () => navigate('/dashboard/recordings?cameraId=' + c.Id) }
      ]}
    >
      <CameraModal
        camera={camera}
        onClose={() => setCamera(null)}
        onSaved={() => {
          setCamera(null);
          setVersion((v) => v + 1);
        }}
      />
    </ResourceView>
  );
}

export default CamerasView;
