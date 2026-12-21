import { useEffect, useState } from 'react';
import { isVideoQuality, type VideoQuality } from '@dashboard/shared/quality';
import { PREF_KEYS, readPref, writePref } from '@/storage/session';

// The quality picked on this phone, for live, recorded, and event video. Auto by default. Every player shares it, so a
// pick on one screen holds on the others.
let current: VideoQuality = 'auto';
let loaded = false;
const listeners = new Set<(value: VideoQuality) => void>();

function set(value: VideoQuality): void {
  current = value;
  for (const listener of listeners) listener(value);
}

/** Load the saved pick once. */
async function load(): Promise<void> {
  if (loaded) return;
  loaded = true;
  const saved = await readPref<string>(PREF_KEYS.videoQuality);
  if (isVideoQuality(saved)) set(saved);
}

/** The picked quality, and a setter that keeps it. */
export function useVideoQuality(): [VideoQuality, (value: VideoQuality) => void] {
  const [value, setValue] = useState<VideoQuality>(current);
  useEffect(() => {
    listeners.add(setValue);
    setValue(current);
    void load();
    return () => {
      listeners.delete(setValue);
    };
  }, []);
  const choose = (next: VideoQuality) => {
    set(next);
    void writePref(PREF_KEYS.videoQuality, next);
  };
  return [value, choose];
}
