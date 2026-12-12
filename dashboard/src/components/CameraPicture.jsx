import { useTranslation } from 'react-i18next';
import Icon from './Icon';
import useSnapshot from '../hooks/useSnapshot';

/** A recent still picture from a camera, or an icon that says why there is none. */
function CameraPicture({ camera, refreshMs = 60000 }) {
  const { t } = useTranslation();
  const online = camera.Active && camera.Status === 'Online';
  const { ref, url, failed } = useSnapshot(camera.Id, { enabled: online, refreshMs });
  const icon = !camera.Active ? 'power' : camera.Status === 'NeedsSignIn' || camera.IsNew ? 'lock' : camera.Status === 'Offline' || failed ? 'alert' : 'video';
  return (
    <span className={'camera-picture' + (online ? '' : ' is-still')} ref={ref}>
      {url ? <img src={url} alt={t('cameras.pictureOf', { name: camera.Name })} /> : <Icon name={icon} size={26} />}
    </span>
  );
}

export default CameraPicture;
