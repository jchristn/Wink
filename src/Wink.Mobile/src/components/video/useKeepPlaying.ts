import { useEventListener } from 'expo';
import type { VideoPlayer } from 'expo-video';
import { useEffect, useRef } from 'react';
import { AppState } from 'react-native';
import { LONG_STALL_MS } from '@dashboard/shared/quality';
import { LIVE_RESUME_AFTER_MS, STALL_LIVE_MS, STALL_RECORDED_MS, StallWatch } from '@dashboard/shared/recovery';
import { useLatest } from '@/data/useLatest';

/** Why a player gave up: it failed, it stood still, or the app came back after a while (live only). */
export type GiveUpReason = 'error' | 'stalled' | 'resume';

/**
 * Watches a player and calls `onGiveUp` when it cannot go on by itself: on an error, when it should play but has not moved
 * for a while (a phone that changed networks often just waits), and, for live video, when the app comes back after a
 * while in the background, because the server stops streams that nobody watches. The caller then asks for a new link.
 *
 * `wanting` says whether the player should be moving now. Live video always should. `onWait(ms)` reports each time video
 * stood still while it should have played, after it first moved: when it moves again, or at once when the wait is long.
 * Auto quality uses it to drop to low.
 */
export function useKeepPlaying(player: VideoPlayer, { live, wanting, onGiveUp, onWait }: { live: boolean; wanting?: () => boolean; onGiveUp: (reason: GiveUpReason) => void; onWait?: (ms: number) => void }) {
  const giveUp = useLatest(onGiveUp);
  const waited = useLatest(onWait);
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
    let lastPosition = -1;
    let moved = false;
    let waitStart: number | null = null;
    let reported = false;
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
      const now = Date.now();
      const moving = position !== lastPosition;
      lastPosition = position;
      if (moving) {
        if (waitStart !== null && !reported && moved) waited.current?.(now - waitStart);
        waitStart = null;
        moved = true;
      } else if (should && moved) {
        if (waitStart === null) {
          waitStart = now - 1000;
          reported = false;
        } else if (!reported && now - waitStart >= LONG_STALL_MS) {
          reported = true;
          waited.current?.(now - waitStart);
        }
      } else waitStart = null;
      if (watch.check(position, should, now)) giveUp.current('stalled');
    }, 1000);
    return () => clearInterval(timer);
  }, [player, live, wants, giveUp, waited]);
}
