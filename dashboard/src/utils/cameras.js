import { streamHost } from '../shared/cameraUrl';

/** Maker and model in one line, or an empty string. */
export function makeAndModel(camera) {
  const [maker, model] = [(camera.Manufacturer || '').trim(), (camera.Model || '').trim()];
  return maker && model.toLowerCase().startsWith(maker.toLowerCase()) ? model : [maker, model].filter(Boolean).join(' ');
}

/** True for a camera that the search found and nobody has set up. */
export function isWaiting(camera) {
  return camera.Active && (camera.IsNew || camera.Status === 'NeedsSignIn');
}

/** Cameras that need someone first, then by name. */
export function sortCameras(cameras) {
  const rank = (c) => (c.IsNew ? 0 : c.Status === 'NeedsSignIn' ? 1 : c.Status === 'Offline' ? 2 : 3);
  return [...cameras].sort((a, b) => rank(a) - rank(b) || a.Name.localeCompare(b.Name));
}

/** The camera as it would be saved after it moved to the address that the search saw. */
export function atDetectedAddress(camera) {
  const moved = (url) => {
    const host = streamHost(url);
    return host && host === streamHost('rtsp://' + camera.Hostname) ? url.replace(/^([a-z]+:\/\/(?:[^@/]*@)?)(\[[^\]]+\]|[^/:?#]+)/i, '$1' + camera.DetectedHostname) : url;
  };
  return { ...camera, Hostname: camera.DetectedHostname, MainStreamUrl: moved(camera.MainStreamUrl), SubStreamUrl: moved(camera.SubStreamUrl) };
}
