import { dashboardUrl } from './dashboardUrl';

const POLL_MS = 1500;
const GIVE_UP_MS = 15 * 60000;

/** Wait until a clip is ready. Rejects when it failed, when it takes too long, or when the signal aborts. */
export async function waitForClip(apiClient, clip, signal) {
  const started = Date.now();
  let current = clip;
  while (current.Status === 'Processing') {
    if (Date.now() - started > GIVE_UP_MS) throw new Error('');
    await new Promise((resolve) => setTimeout(resolve, POLL_MS));
    if (signal && signal.aborted) throw new DOMException('Aborted', 'AbortError');
    current = await apiClient.get('clips', clip.Id);
  }
  if (current.Status !== 'Ready') throw new Error(current.StatusMessage || '');
  return current;
}

/** Save a clip as a file. The server answers with a download, so the page stays open. */
export async function downloadClip(apiClient, id) {
  const link = await apiClient.linkClip(id);
  const a = document.createElement('a');
  a.href = apiClient.downloadUrl(link);
  a.rel = 'noopener';
  a.download = '';
  document.body.appendChild(a);
  a.click();
  a.remove();
}

/** Address of the public page of a shared clip, on the address the dashboard was opened on. */
export function shareUrl(shareToken, location = window.location) {
  return dashboardUrl(location) + '/share/' + encodeURIComponent(shareToken);
}
