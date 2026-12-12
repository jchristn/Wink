import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import CameraPicture from './CameraPicture';
import StatusBadge from './StatusBadge';
import Icon from './Icon';
import { cameraPath } from '../routes';
import { isWaiting, makeAndModel } from '../utils/cameras';

/** One camera on the wall. A camera that waits for a name and sign-in has a button for that instead of a link. */
function CameraTile({ camera, onSetUp }) {
  const { t } = useTranslation();
  const details = makeAndModel(camera);
  if (isWaiting(camera)) {
    return (
      <article className="camera-tile is-waiting">
        <div className="camera-tile-setup">
          <Icon name={camera.IsNew ? 'video' : 'lock'} size={26} />
          <strong>{camera.IsNew ? t('enums.eventType.CameraDiscovered') : t('cameras.needsSignIn', { name: camera.Name })}</strong>
          <span className="muted">{details || camera.Hostname}</span>
          <button type="button" className="button button-primary button-sm" onClick={() => onSetUp(camera)}>
            {camera.IsNew ? t('cameras.setUp') : t('cameras.signIn')}
          </button>
        </div>
      </article>
    );
  }
  return (
    <Link to={cameraPath(camera.Id)} className="camera-tile">
      <CameraPicture camera={camera} />
      <span className="camera-tile-bar">
        <span className="camera-tile-name">
          <strong className="truncate">{camera.Name}</strong>
          {camera.Location ? <span className="muted truncate">{camera.Location}</span> : null}
        </span>
        <StatusBadge kind="camera" value={camera.Status} />
      </span>
    </Link>
  );
}

export default CameraTile;
