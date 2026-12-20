import { useEventListener } from 'expo';
import type { VideoPlayer } from 'expo-video';
import { useEffect, useRef } from 'react';
import { AppState } from 'react-native';
import { LIVE_RESUME_AFTER_MS, STALL_LIVE_MS, STALL_RECORDED_MS, StallWatch } from '@dashboard/shared/recovery';
import { useLatest } from '@/data/useLatest';

/** Why a player gave up: it failed, it stood still, or the app came back after a while (live only). */
export type GiveUpReason = 'error' | 'stalled' | 'resume';

/**
 * Watches a player and calls `onGiveUp` when it cannot go on by itself: on an error, when it should play but has not moved
 * for a while (a phone that changed networks often just waits), and, for live video, when the app comes back after a
 * while in the background, because the server stops streams that nobody watches. The caller then asks for a new link.
 *
 * `wanting` says whether the player should be moving now. Live video always should.
 */
export function useKeepPlaying(player: VideoPlayer, { live, wanting, onGiveUp }: { live: boolean; wanting?: () => boolean; onGiveUp: (reason: GiveUpReason) => void }) {
  const giveUp = useLatest(onGiveUp);
  const wants = useLatest(wanting);
  const active = useRef(AppState.currentState === 'active');

  useEventListener(player, 'statusChange', ({ status }) => {
    if (status === 'error') giveUp.current('error');
  });

  useEffect(() => {
    let hiddenAt: number | null = null;
    const subscription = AppState.addEventListener('change', (state) => {
      active.current = state === 'active';
      if (state !== 'active') {
        if (hiddenAt === null) hiddenAt = Date.now();
        return;
      }
      const away = hiddenAt === null ? 0 : Date.now() - hiddenAt;
      hiddenAt = null;
      if (live && away > LIVE_RESUME_AFTER_MS) giveUp.current('resume');
    });
    return () => subscription.remove();
  }, [live, giveUp]);

  useEffect(() => {
    const watch = new StallWatch(live ? STALL_LIVE_MS : STALL_RECORDED_MS);
    watch.reset(Date.now());
    const timer = setInterval(() => {
      let position = 0;
      let status = 'idle';
      let playing = false;
      try {
        position = player.currentTime;
        status = player.status;
        playing = player.playing;
      } catch {
        // Released.
        return;
      }
      const should = active.current && status !== 'idle' && status !== 'error' && (wants.current ? wants.current() : live || playing || status === 'loading');
      if (watch.check(position, should, Date.now())) giveUp.current('stalled');
    }, 1000);
    return () => clearInterval(timer);
  }, [player, live, wants, giveUp]);
}
