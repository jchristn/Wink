import { Directory, File, Paths } from 'expo-file-system';
import { createDownloadResumable } from 'expo-file-system/legacy';
import * as MediaLibrary from 'expo-media-library';
import * as Sharing from 'expo-sharing';
import type { WinkClient } from '@dashboard/shared/client';
import type { Clip } from '@dashboard/shared/types';

/** A file name that every system accepts, made from the clip's name. */
export function clipFileName(clip: Pick<Clip, 'Name' | 'Id'>): string {
  const name = clip.Name.replace(/[\\/:*?"<>|\u0000-\u001f]+/g, '-').replace(/^[.\s-]+|[.\s-]+$/g, '').slice(0, 80);
  return (name || clip.Id) + '.mp4';
}

/** Share of a clip's download that has arrived, from 0 to 1. */
export type DownloadProgress = (share: number) => void;

/**
 * Download a clip to the cache, reporting progress. The last clip stays there, so saving or sharing it again does not
 * download it again. Copies of other clips are removed first: an app that received one may still be reading it.
 */
async function download(client: WinkClient, clip: Clip, onProgress?: DownloadProgress): Promise<string> {
  const root = new Directory(Paths.cache, 'clips');
  const folder = new Directory(root, clip.Id);
  const file = new File(folder, clipFileName(clip));
  if (file.exists && clip.SizeBytes > 0 && file.size === clip.SizeBytes) {
    onProgress?.(1);
    return file.uri;
  }

  if (root.exists) root.delete();
  folder.create({ intermediates: true, idempotent: true });
  const link = await client.linkClip(clip.Id);
  const task = createDownloadResumable(client.downloadUrl(link), file.uri, {}, ({ totalBytesWritten, totalBytesExpectedToWrite }) => {
    const total = totalBytesExpectedToWrite > 0 ? totalBytesExpectedToWrite : clip.SizeBytes;
    if (total > 0) onProgress?.(Math.min(1, totalBytesWritten / total));
  });
  const result = await task.downloadAsync();
  if (!result || result.status < 200 || result.status >= 300) {
    if (file.exists) file.delete();
    throw new Error('Download failed with status ' + (result ? result.status : 'unknown'));
  }
  return result.uri;
}

/** Offer a clip to other apps. */
export async function shareClip(client: WinkClient, clip: Clip, onProgress?: DownloadProgress): Promise<void> {
  await Sharing.shareAsync(await download(client, clip, onProgress), { mimeType: 'video/mp4', UTI: 'public.mpeg-4', dialogTitle: clip.Name });
}

/** Put a clip in the phone's photos. False when the person does not allow it. */
export async function saveClipToPhone(client: WinkClient, clip: Clip, onProgress?: DownloadProgress): Promise<boolean> {
  const { granted } = await MediaLibrary.requestPermissionsAsync(true, []);
  if (!granted) return false;
  await MediaLibrary.Asset.create(await download(client, clip, onProgress));
  return true;
}
