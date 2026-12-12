import { Directory, File, Paths } from 'expo-file-system';
import * as MediaLibrary from 'expo-media-library';
import * as Sharing from 'expo-sharing';
import type { WinkClient } from '@dashboard/shared/client';
import type { Clip } from '@dashboard/shared/types';

/** A file name that every system accepts, made from the clip's name. */
export function clipFileName(clip: Pick<Clip, 'Name' | 'Id'>): string {
  const name = clip.Name.replace(/[\\/:*?"<>|\u0000-\u001f]+/g, '-').replace(/^[.\s-]+|[.\s-]+$/g, '').slice(0, 80);
  return (name || clip.Id) + '.mp4';
}

/** Download a clip to the cache. Copies from earlier are removed first: an app that received one may still be reading it. */
async function download(client: WinkClient, clip: Clip): Promise<string> {
  const folder = new Directory(Paths.cache, 'clips');
  if (folder.exists) folder.delete();
  folder.create({ intermediates: true, idempotent: true });
  const link = await client.linkClip(clip.Id);
  return (await File.downloadFileAsync(client.downloadUrl(link), new File(folder, clipFileName(clip)), { idempotent: true })).uri;
}

/** Offer a clip to other apps. */
export async function shareClip(client: WinkClient, clip: Clip): Promise<void> {
  await Sharing.shareAsync(await download(client, clip), { mimeType: 'video/mp4', UTI: 'public.mpeg-4', dialogTitle: clip.Name });
}

/** Put a clip in the phone's photos. False when the person does not allow it. */
export async function saveClipToPhone(client: WinkClient, clip: Clip): Promise<boolean> {
  // Only adding is asked for: the app never reads the person's photos.
  const { granted } = await MediaLibrary.requestPermissionsAsync(true, []);
  if (!granted) return false;
  await MediaLibrary.Asset.create(await download(client, clip));
  return true;
}
