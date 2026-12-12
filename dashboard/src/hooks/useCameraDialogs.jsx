import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import CameraModal, { NEW_CAMERA } from '../components/CameraModal';
import CameraSetupModal from '../components/CameraSetupModal';
import ConfirmModal from '../components/ConfirmModal';
import { JsonViewerModal } from '../components/JsonViewer';
import { describeError } from '../utils/errors';

/**
 * The dialogs that every page with cameras shares: set up, move to a new address, edit, add by hand, delete, and JSON.
 * Render `dialogs` once on the page.
 */
export function useCameraDialogs({ onChanged, onDeleted = onChanged }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const [dialog, setDialog] = useState(null);
  const [deleteError, setDeleteError] = useState(null);
  const close = () => setDialog(null);
  const of = (kind) => (dialog && dialog.kind === kind ? dialog.camera : null);

  const open = (kind, camera) => {
    setDeleteError(null);
    setDialog({ kind, camera });
  };
  const done = (camera) => {
    close();
    onChanged(camera);
  };

  const setActive = async (camera, active) => {
    try {
      await apiClient.update('cameras', camera.Id, { ...camera, Password: null, Active: active });
      notify('success', 'form.saved');
      onChanged();
    } catch (err) {
      notify('error', 'form.failed', {}, describeError(t, err));
    }
  };

  const remove = async () => {
    try {
      await apiClient.remove('cameras', dialog.camera.Id);
      close();
      notify('success', 'form.deleted', { count: 1 });
      onDeleted();
    } catch (err) {
      setDeleteError(describeError(t, err));
    }
  };

  const dialogs = (
    <>
      <CameraSetupModal camera={of('setup') || of('move')} moved={!!of('move')} onClose={close} onSaved={done} onManual={(camera) => open('edit', camera)} />
      <CameraModal camera={of('edit')} onClose={close} onSaved={done} />
      <JsonViewerModal open={!!of('json')} onClose={close} title={t('cameras.camera')} subtitle={of('json') && of('json').Id} value={of('json')} filename={of('json') ? of('json').Id + '.json' : null} />
      <ConfirmModal
        open={!!of('delete')}
        danger
        title={of('delete') ? t('cameras.deleteTitle', { name: of('delete').Name }) : ''}
        message={t('cameras.deleteHelp')}
        confirmLabel={t('common.delete')}
        error={deleteError}
        onCancel={close}
        onConfirm={remove}
      />
    </>
  );

  /** Entries for the menu of a camera. */
  const menu = (camera) => [
    { id: 'signin', label: t('cameras.signIn'), icon: 'key', hidden: !camera.Hostname, onClick: () => open('setup', camera) },
    { id: 'edit', label: t('cameras.settings'), icon: 'edit', onClick: () => open('edit', camera) },
    { id: 'power', label: camera.Active ? t('cameras.turnOff') : t('cameras.turnOn'), icon: 'power', onClick: () => setActive(camera, !camera.Active) },
    { id: 'json', label: t('common.viewJson'), icon: 'code', onClick: () => open('json', camera) },
    { id: 'delete', label: t('common.delete'), icon: 'trash', danger: true, onClick: () => open('delete', camera) }
  ];

  return { dialogs, menu, setUp: (c) => open('setup', c), move: (c) => open('move', c), edit: (c) => open('edit', c), add: () => open('edit', { ...NEW_CAMERA }) };
}

export default useCameraDialogs;
