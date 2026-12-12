import { useEffect, useRef, useState } from 'react';
import { useAuth } from '../context/AuthContext';

// Each picture makes the server open the camera's stream, so only a few are taken at once.
const MAX_AT_ONCE = 3;
const waiting = [];
let running = 0;

function next() {
  while (running < MAX_AT_ONCE && waiting.length) {
    running += 1;
    waiting
      .shift()()
      .finally(() => {
        running -= 1;
        next();
      });
  }
}

/**
 * A picture from a camera, taken again every `refreshMs` while the element is on screen and the tab is visible. Returns
 * the element ref, the picture URL (the last one stays when a new one fails), and whether the last try failed.
 */
export function useSnapshot(cameraId, { enabled = true, refreshMs = 60000 } = {}) {
  const { apiClient } = useAuth();
  const ref = useRef(null);
  const [onScreen, setOnScreen] = useState(typeof IntersectionObserver === 'undefined');
  const [url, setUrl] = useState(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    if (typeof IntersectionObserver === 'undefined' || !ref.current) return undefined;
    const observer = new IntersectionObserver((entries) => setOnScreen(entries[entries.length - 1].isIntersecting), { rootMargin: '100px' });
    observer.observe(ref.current);
    return () => observer.disconnect();
  }, []);

  useEffect(() => {
    if (!enabled || !onScreen || !apiClient) return undefined;
    const abort = new AbortController();
    let timer = null;
    const take = async () => {
      if (abort.signal.aborted) return;
      if (!document.hidden) {
        try {
          const blob = await apiClient.getSnapshot(cameraId, abort.signal);
          setUrl(URL.createObjectURL(blob));
          setFailed(false);
        } catch {
          if (abort.signal.aborted) return;
          setFailed(true);
        }
      }
      timer = setTimeout(queue, refreshMs);
    };
    const queue = () => {
      waiting.push(take);
      next();
    };
    queue();
    return () => {
      abort.abort();
      clearTimeout(timer);
    };
  }, [apiClient, cameraId, enabled, onScreen, refreshMs]);

  useEffect(() => () => url && URL.revokeObjectURL(url), [url]);

  return { ref, url, failed };
}

export default useSnapshot;
