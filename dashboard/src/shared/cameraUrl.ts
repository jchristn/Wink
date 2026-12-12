// Checks on stream URLs that both apps make before they ask the server.

const SCHEMES = ['rtsp:', 'rtsps:', 'http:', 'https:'];

/** True when the server would accept a stream URL. */
export function isStreamUrl(value: string | null | undefined): boolean {
  const match = /^([a-z]+:)\/\/([^\s/?#]+)/i.exec(String(value || '').trim());
  return !!match && SCHEMES.includes(match[1].toLowerCase()) && match[2].replace(/^.*@/, '').length > 0;
}

/** Host of a stream URL without credentials, brackets, or port. Null when the URL is not valid. */
export function streamHost(value: string | null | undefined): string | null {
  if (!isStreamUrl(value)) return null;
  const authority = /^[a-z]+:\/\/([^\s/?#]+)/i.exec(String(value).trim())![1].replace(/^.*@/, '');
  const v6 = /^\[([^\]]+)\]/.exec(authority);
  return (v6 ? v6[1] : authority.replace(/:\d+$/, '')).toLowerCase();
}

interface Addressed {
  Hostname?: string | null;
  MainStreamUrl?: string | null;
  SubStreamUrl?: string | null;
}

function hosts(camera: Addressed): string[] {
  return [camera.Hostname ? camera.Hostname.trim().toLowerCase() : null, streamHost(camera.MainStreamUrl), streamHost(camera.SubStreamUrl)].filter((h): h is string => !!h);
}

/** True when an edit points a camera at a new host. The server then wants the password again. */
export function addressChanged(before: Addressed, after: Addressed): boolean {
  const known = hosts(before);
  return hosts(after).some((h) => !known.includes(h));
}
