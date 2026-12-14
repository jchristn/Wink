// Shares the session between the dashboard's tabs and windows in one browser. Without "Stay signed in" the session is kept
// in sessionStorage, which a new tab or window does not get, so opening a page in a new window used to show the sign-in
// page. A new tab asks the open ones for their session, and they tell each other when it is renewed or ended. Only pages
// of the same origin can use the channel.

const CHANNEL = 'wink.session';
const ASK_WAIT_MS = 400;

function open() {
  try {
    return typeof BroadcastChannel === 'function' ? new BroadcastChannel(CHANNEL) : null;
  } catch {
    return null;
  }
}

/** Asks the other open tabs for their session. Resolves to a token, or null when none answers in time. */
export function askOtherTabs(waitMs = ASK_WAIT_MS) {
  const channel = open();
  if (!channel) return Promise.resolve(null);
  return new Promise((resolve) => {
    const finish = (token) => {
      clearTimeout(timer);
      channel.close();
      resolve(token);
    };
    const timer = setTimeout(() => finish(null), waitMs);
    channel.onmessage = (e) => {
      if (e.data && e.data.type === 'session' && typeof e.data.token === 'string') finish(e.data.token);
    };
    channel.postMessage({ type: 'ask' });
  });
}

/**
 * Answers the other tabs while this one is signed in. getToken returns the current token. onRenewed(token, previous) is
 * called when another tab renewed a session, and onEnded(token) when another tab signed out. Returns a function that
 * stops listening.
 */
export function shareSession(getToken, onRenewed, onEnded) {
  const channel = open();
  if (!channel) return () => {};
  channel.onmessage = (e) => {
    const data = e.data || {};
    const token = getToken();
    if (data.type === 'ask' && token) channel.postMessage({ type: 'session', token });
    else if (data.type === 'renewed' && typeof data.token === 'string') onRenewed(data.token, data.previous);
    else if (data.type === 'ended') onEnded(data.token);
  };
  return () => channel.close();
}

/** Tells the other tabs that a session was replaced by a new token. */
export function announceRenewed(token, previous) {
  const channel = open();
  if (!channel) return;
  channel.postMessage({ type: 'renewed', token, previous });
  channel.close();
}

/** Tells the other tabs that a session was signed out. */
export function announceEnded(token) {
  const channel = open();
  if (!channel) return;
  channel.postMessage({ type: 'ended', token });
  channel.close();
}
