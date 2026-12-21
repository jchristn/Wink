import { START_LIMIT_MS, STALL_LIVE_MS, STALL_RECORDED_MS, StallWatch, retryDelay } from '../shared/recovery';
import { LONG_STALL_MS } from '../shared/quality';

/** True on an iPhone or iPad, also an iPad that calls itself a Mac. */
export function isAppleMobile(nav = typeof navigator === 'undefined' ? null : navigator) {
  if (!nav) return false;
  return /iPad|iPhone|iPod/.test(nav.userAgent || '') || (nav.platform === 'MacIntel' && nav.maxTouchPoints > 1);
}

/**
 * True when the browser's own HLS player should play, rather than hls.js. Apple's player on iPhone and iPad handles weak
 * and changing networks (Wi-Fi to cellular) better than hls.js does there, and it is the only choice without Media Source.
 */
export function prefersNative(element, hlsSupported, nav) {
  if (!hlsSupported) return true;
  const native = !!(element && element.canPlayType && element.canPlayType('application/vnd.apple.mpegurl'));
  return native && isAppleMobile(nav);
}

/** Loading rules for a connection that is slow or drops for a moment: wait longer, try more often, back off. */
function policy(maxLoadTimeMs, errorRetries) {
  return {
    default: {
      maxTimeToFirstByteMs: 10000,
      maxLoadTimeMs,
      timeoutRetry: { maxNumRetry: 4, retryDelayMs: 500, maxRetryDelayMs: 4000 },
      errorRetry: { maxNumRetry: errorRetries, retryDelayMs: 1000, maxRetryDelayMs: 8000 }
    }
  };
}

/** hls.js settings for live or recorded video. Exported for tests. */
export function hlsConfig(live, startPosition = -1) {
  const shared = {
    manifestLoadPolicy: policy(20000, 3),
    playlistLoadPolicy: policy(20000, 4),
    fragLoadPolicy: policy(live ? 20000 : 60000, 6),
    capLevelToPlayerSize: true
  };
  if (live) {
    // Three pieces behind live leaves room for a slow moment on a phone network; the player speeds up a little to catch up.
    return { ...shared, liveSyncDurationCount: 3, liveMaxLatencyDurationCount: 10, maxLiveSyncPlaybackRate: 1.1, maxBufferLength: 20, backBufferLength: 10 };
  }
  return { ...shared, startPosition, maxBufferLength: 30, maxMaxBufferLength: 120, backBufferLength: 60 };
}

/**
 * Play an HLS link in a video element and keep it playing. Small faults are repaired in place: network errors load again
 * after a growing wait, decoding errors reset the decoder, and a player that should play but stands still is nudged.
 * `onFatal(reason)` runs once when this cannot help any more, for example when the link expired; the caller then asks the
 * server for a new link. Returns `{ destroy, hls }`.
 *
 * @param {HTMLVideoElement} element
 * @param {string} url
 * `onWait(ms)` reports each time video stopped to wait for data while it should have played, once it plays again, or at
 * once when the wait is long; Auto quality uses it to drop to low. Waits right after a seek do not count.
 *
 * Returns `seek(seconds)` and `position()` too: use them instead of `currentTime`, because Safari on iPhone cannot seek a
 * player that has not played yet. The position waits here until it plays.
 *
 * @param {{ live?: boolean, startPosition?: number, onFatal: (reason: string) => void, onWait?: (ms: number) => void }} options
 */
export async function openStream(element, url, { live = false, startPosition = -1, onFatal, onWait }) {
  const { default: Hls } = await import('hls.js');
  let closed = false;
  let failed = false;
  let hls = null;
  let started = false;
  let nudged = false;
  let mediaRepairs = 0;
  let networkRepairs = 0;
  let repairTimer = null;
  // Since when it should play but has not started. A paused player, as on an iPhone until Play is tapped, does not count.
  let startWait = null;
  const watch = new StallWatch(live ? STALL_LIVE_MS : STALL_RECORDED_MS);

  const fail = (reason) => {
    if (closed || failed) return;
    failed = true;
    onFatal(reason);
  };

  // A wait for data that started while the player should play, and whether it was already reported as long.
  let waitStart = null;
  let waitReported = false;
  let lastSeek = 0;
  const endWait = () => {
    if (waitStart !== null && !waitReported && onWait) onWait(Date.now() - waitStart);
    waitStart = null;
  };
  const onWaiting = () => {
    if (!started || element.paused || Date.now() - lastSeek < 1000) return;
    waitStart = Date.now();
    waitReported = false;
  };
  const onSeeking = () => {
    lastSeek = Date.now();
    waitStart = null;
  };
  const onPause = () => {
    waitStart = null;
  };
  // Where to go once it plays. Set while Safari on iPhone would drop the seek, or freeze on it.
  let pendingSeek = null;
  const onPlaying = () => {
    started = true;
    nudged = false;
    endWait();
    if (pendingSeek !== null) {
      const target = pendingSeek;
      pendingSeek = null;
      element.currentTime = target;
    }
  };
  const onProgress = () => {
    // Video arrived, so the network is back.
    networkRepairs = 0;
  };
  const onNativeError = () => fail('media');
  const onMetadata = () => {
    if (pendingSeek === null || element.paused) return;
    element.currentTime = pendingSeek;
    pendingSeek = null;
  };
  element.addEventListener('playing', onPlaying);
  element.addEventListener('waiting', onWaiting);
  element.addEventListener('seeking', onSeeking);
  element.addEventListener('pause', onPause);

  const native = prefersNative(element, Hls.isSupported());
  if (native) {
    if (startPosition > 0) pendingSeek = startPosition;
    element.addEventListener('error', onNativeError);
    element.addEventListener('loadedmetadata', onMetadata, { once: true });
    element.src = url;
  } else {
    hls = new Hls(hlsConfig(live, startPosition));
    hls.on(Hls.Events.FRAG_BUFFERED, onProgress);
    hls.on(Hls.Events.ERROR, (_, data) => {
      if (!data.fatal || closed) return;
      const status = data.response && data.response.code;
      if (data.type === Hls.ErrorTypes.MEDIA_ERROR && mediaRepairs < 2) {
        mediaRepairs += 1;
        if (mediaRepairs === 2) hls.swapAudioCodec();
        hls.recoverMediaError();
        return;
      }
      // 4xx means the link expired or the video is gone: only a new link helps.
      const clientError = status >= 400 && status < 500;
      if (data.type === Hls.ErrorTypes.NETWORK_ERROR && !clientError && networkRepairs < 3) {
        const wait = retryDelay(networkRepairs);
        networkRepairs += 1;
        clearTimeout(repairTimer);
        repairTimer = setTimeout(() => {
          if (closed) return;
          if (!hls.levels || hls.levels.length === 0) hls.loadSource(url);
          else hls.startLoad(live ? -1 : element.currentTime);
        }, wait);
        return;
      }
      fail(clientError ? 'link' : data.type === Hls.ErrorTypes.MEDIA_ERROR ? 'media' : 'network');
    });
    hls.loadSource(url);
    hls.attachMedia(element);
  }

  // Unstick a player that should play but does not move. The first time, load again from where it stands (live: from near
  // the live edge); the second time, give up so the caller starts over with a new link.
  const nudge = () => {
    if (live) {
      const edge = hls ? hls.liveSyncPosition : element.seekable.length ? element.seekable.end(element.seekable.length - 1) - 6 : null;
      if (edge && Number.isFinite(edge) && edge > element.currentTime) element.currentTime = edge;
      else if (hls) hls.startLoad(-1);
    } else if (hls) {
      hls.startLoad(element.currentTime);
    } else {
      element.currentTime = element.currentTime + 0.1;
    }
  };
  let lastSeen = -1;
  const tick = setInterval(() => {
    if (closed || failed) return;
    if (element.currentTime !== lastSeen) {
      // It moves, so earlier repairs worked, and a wait is over.
      lastSeen = element.currentTime;
      nudged = false;
      mediaRepairs = 0;
      if (waitStart !== null && Date.now() - waitStart > 500) endWait();
    }
    if (waitStart !== null && !waitReported && onWait && Date.now() - waitStart >= LONG_STALL_MS) {
      waitReported = true;
      onWait(Date.now() - waitStart);
    }
    if (!started) {
      if (element.paused) startWait = null;
      else if (startWait === null) startWait = Date.now();
      else if (Date.now() - startWait > START_LIMIT_MS) fail('start');
      return;
    }
    // Hidden pages are slowed down by the browser and do not count.
    const wanting = !element.paused && !element.ended && !element.seeking && !document.hidden;
    if (!watch.check(element.currentTime, wanting, Date.now())) return;
    if (nudged) fail('stalled');
    else {
      nudged = true;
      nudge();
    }
  }, 1000);

  const destroy = () => {
    if (closed) return;
    closed = true;
    clearInterval(tick);
    clearTimeout(repairTimer);
    element.removeEventListener('playing', onPlaying);
    element.removeEventListener('waiting', onWaiting);
    element.removeEventListener('seeking', onSeeking);
    element.removeEventListener('pause', onPause);
    element.removeEventListener('error', onNativeError);
    element.removeEventListener('loadedmetadata', onMetadata);
    if (hls) hls.destroy();
    element.removeAttribute('src');
    element.load();
  };

  const seek = (seconds) => {
    if (native && !started) pendingSeek = seconds;
    else element.currentTime = seconds;
  };
  const position = () => (pendingSeek !== null ? pendingSeek : element.currentTime);

  return { destroy, hls, seek, position };
}
