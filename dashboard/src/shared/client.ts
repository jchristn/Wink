// Wink API client, shared by the dashboard and the mobile app. It uses only fetch and URLSearchParams.
import type {
  AiCatalog,
  AiConnection,
  NotificationCamera,
  NotificationChannel,
  NotificationChannelSave,
  NotificationDelivery,
  NotificationDevice,
  NotificationDeviceRegister,
  NotificationDeviceUpdate,
  RelayStatus,
  AiTestResult,
  Camera,
  CameraClockResult,
  CameraDevice,
  CameraDeviceChange,
  CameraEvent,
  CameraSignIn,
  Clip,
  ClipCreate,
  SharedClip,
  DiscoveryStatus,
  EnumerationResult,
  EventHeatmap,
  EventHeatmapQuery,
  Health,
  MediaLink,
  OnvifProbeResult,
  Overview,
  Page,
  Playback,
  Principal,
  Query,
  ServerInfo,
  SignInDetails,
  StreamTestResult,
  Timeline,
  TokenResponse
} from './types';
import type { StreamQuality } from './quality';

export const DEFAULT_SERVER_URL = 'http://127.0.0.1:8800';

/** Kinds of records with the same list, read, create, update, and delete routes. */
export type Collection = 'cameras' | 'recordings' | 'clips' | 'events' | 'ai/connections' | 'users' | 'credentials' | 'sessions' | 'audit'
  | 'notifications/devices' | 'notifications/channels' | 'notifications/deliveries';

interface ApiErrorDetails {
  status?: number;
  code?: string | null;
  message?: string;
  details?: string[];
  requestId?: string | null;
  body?: unknown;
  network?: boolean;
}

/** An error from the server, or a network failure when `network` is true. */
export class ApiError extends Error {
  status: number;
  code: string | null;
  details: string[];
  requestId: string | null;
  body: unknown;
  network: boolean;

  constructor({ status = 0, code = null, message = '', details = [], requestId = null, body = null, network = false }: ApiErrorDetails) {
    super(message || (network ? 'Network error' : 'HTTP ' + status));
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.details = Array.isArray(details) ? details : [];
    this.requestId = requestId;
    this.body = body;
    this.network = network;
  }
}

/** Remove surrounding whitespace and trailing slashes from a server URL. */
export function normalizeBaseUrl(url: string | null | undefined): string {
  return String(url || '')
    .trim()
    .replace(/\/+$/, '');
}

/** True for an absolute http or https URL. */
export function isServerUrl(url: string): boolean {
  return /^https?:\/\/[^\s/]+/i.test(normalizeBaseUrl(url));
}

/** True when a password would travel unencrypted to another machine. */
export function isInsecureUrl(url: string): boolean {
  return /^http:\/\//i.test(normalizeBaseUrl(url)) && !/^http:\/\/(localhost|127\.\d+\.\d+\.\d+|\[::1\])(:|\/|$)/i.test(normalizeBaseUrl(url));
}

export function buildQuery(params: Query | null | undefined): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params || {})) {
    if (value === undefined || value === null || value === '') continue;
    search.append(key, value instanceof Date ? value.toISOString() : String(value));
  }
  const text = search.toString();
  return text ? '?' + text : '';
}

function cameraPath(id: string): string {
  return '/api/v1/cameras/' + encodeURIComponent(id);
}

export interface ClientOptions {
  fetchImpl?: typeof fetch;
  locale?: string | null;
  /** Called when the server rejects the session token. */
  onUnauthorized?: () => void;
}

interface SendOptions {
  query?: Query | null;
  body?: unknown;
  headers?: Record<string, string>;
  signal?: AbortSignal;
  auth?: boolean;
  /** Give up after this many milliseconds with a network error, so a player can try again. No limit when left out. */
  timeoutMs?: number;
}

/** Longest wait for a link to recorded video or a clip. */
const LINK_TIMEOUT_MS = 20000;

/** Longest wait for a live link. The server may first have to reach the camera and wait for its first video. */
const LIVE_TIMEOUT_MS = 45000;

export interface RawRequest {
  method: string;
  path: string;
  query?: Query | null;
  headers?: Record<string, string>;
  body?: string | null;
  signal?: AbortSignal;
  auth?: boolean;
}

/** Typed access to the Wink server. The session token stays in memory and is never logged. */
export class WinkClient {
  readonly baseUrl: string;
  private readonly token: string | null;
  private readonly options: ClientOptions;

  constructor(baseUrl: string, token: string | null = null, options: ClientOptions = {}) {
    this.baseUrl = normalizeBaseUrl(baseUrl);
    this.token = token || null;
    this.options = options;
  }

  url(path: string, query?: Query | null): string {
    return this.baseUrl + path + buildQuery(query);
  }

  /** Absolute URL of a media link that the server returned. */
  mediaUrl(link: { Url: string } | string): string {
    const url = typeof link === 'string' ? link : link.Url;
    return isServerUrl(url) ? url : this.baseUrl + url;
  }

  /** Absolute URL that saves a media link as a file instead of playing it. */
  downloadUrl(link: { Url: string } | string): string {
    const url = this.mediaUrl(link);
    return url + (url.includes('?') ? '&' : '?') + 'download=true';
  }

  headers(withBody = false): Record<string, string> {
    const headers: Record<string, string> = { Accept: 'application/json' };
    if (withBody) headers['Content-Type'] = 'application/json';
    if (this.token) headers.Authorization = 'Bearer ' + this.token;
    if (this.options.locale) headers['Accept-Language'] = this.options.locale;
    return headers;
  }

  private async call(url: string, init: RequestInit, timeoutMs?: number): Promise<Response> {
    const run = this.options.fetchImpl || fetch;
    if (!timeoutMs) {
      try {
        return await run(url, init);
      } catch (err) {
        if (err instanceof Error && err.name === 'AbortError') throw err;
        throw new ApiError({ network: true, message: err instanceof Error ? err.message : 'Network error' });
      }
    }

    // The caller's signal still cancels; the timer cancels too, and then it is a network error.
    const controller = new AbortController();
    const outer = init.signal;
    const cancel = () => controller.abort();
    if (outer) {
      if (outer.aborted) controller.abort();
      else outer.addEventListener('abort', cancel);
    }
    let timedOut = false;
    const timer = setTimeout(() => {
      timedOut = true;
      controller.abort();
    }, timeoutMs);
    try {
      return await run(url, { ...init, signal: controller.signal });
    } catch (err) {
      if (timedOut) throw new ApiError({ network: true, message: 'The server did not answer in time.' });
      if (err instanceof Error && err.name === 'AbortError') throw err;
      throw new ApiError({ network: true, message: err instanceof Error ? err.message : 'Network error' });
    } finally {
      clearTimeout(timer);
      if (outer) outer.removeEventListener('abort', cancel);
    }
  }

  async request<T>(method: string, path: string, { query = null, body, headers = {}, signal, auth = true, timeoutMs }: SendOptions = {}): Promise<T> {
    const hasBody = body !== undefined && body !== null;
    const all = { ...this.headers(hasBody), ...headers };
    if (!auth) delete all.Authorization;
    const response = await this.call(this.url(path, query), { method, headers: all, signal, body: hasBody ? JSON.stringify(body) : undefined }, timeoutMs);
    const text = await response.text().catch(() => '');
    let data: unknown = null;
    if (text) {
      try {
        data = JSON.parse(text);
      } catch {
        data = text;
      }
    }

    if (!response.ok) {
      if (response.status === 401 && auth && this.options.onUnauthorized) this.options.onUnauthorized();
      const err = (data && typeof data === 'object' ? data : {}) as { Error?: string; Message?: string; Details?: string[]; RequestId?: string };
      throw new ApiError({
        status: response.status,
        code: err.Error || null,
        message: err.Message || (typeof data === 'string' ? data : '') || 'HTTP ' + response.status,
        details: err.Details || [],
        requestId: err.RequestId || response.headers.get('x-request-id'),
        body: data
      });
    }
    return data as T;
  }

  // Sign-in
  signIn({ email, password, accessKey, secretKey }: SignInDetails): Promise<TokenResponse> {
    const body = accessKey ? { AccessKey: accessKey, SecretKey: secretKey } : { Email: email, Password: password };
    return this.request('POST', '/v1.0/token', { auth: false, body });
  }

  refreshToken(): Promise<TokenResponse> {
    return this.request('POST', '/v1.0/token/refresh');
  }

  signOut(): Promise<void> {
    return this.request('DELETE', '/v1.0/token');
  }

  whoAmI(): Promise<Principal> {
    return this.request('GET', '/v1.0/token/details');
  }

  /** Change the password of the person signed in. It ends every session of that person, this one included. */
  changePassword(currentPassword: string, newPassword: string): Promise<void> {
    return this.request('POST', '/v1.0/token/password', { body: { CurrentPassword: currentPassword, NewPassword: newPassword } });
  }

  // System
  getHealth(): Promise<Health> {
    return this.request('GET', '/v1.0/api/health', { auth: false });
  }

  getServerInfo(): Promise<ServerInfo> {
    return this.request('GET', '/v1.0/api/server-info');
  }

  getOverview(): Promise<Overview> {
    return this.request('GET', '/api/v1/overview');
  }

  getOpenApiSpec(): Promise<unknown> {
    return this.request('GET', '/openapi.json', { auth: false });
  }

  // Records
  async list<T>(collection: Collection | 'request-history', query: Query = {}, signal?: AbortSignal): Promise<Page<T>> {
    const path = collection === 'request-history' ? '/v1.0/api/request-history' : '/api/v1/' + collection;
    const r = await this.request<EnumerationResult<T>>('GET', path, { query, signal });
    return { items: r.Objects || [], totalCount: Number(r.TotalRecords || 0), continuationToken: r.ContinuationToken || null, endOfResults: !!r.EndOfResults };
  }

  get<T>(collection: Collection, id: string): Promise<T> {
    return this.request('GET', '/api/v1/' + collection + '/' + encodeURIComponent(id));
  }

  create<T>(collection: Collection, body: unknown): Promise<T> {
    return this.request('POST', '/api/v1/' + collection, { body });
  }

  update<T>(collection: Collection, id: string, body: unknown): Promise<T> {
    return this.request('PUT', '/api/v1/' + collection + '/' + encodeURIComponent(id), { body });
  }

  remove(collection: Collection, id: string): Promise<void> {
    return this.request('DELETE', '/api/v1/' + collection + '/' + encodeURIComponent(id));
  }

  // Cameras
  listCameras(query: Query = {}): Promise<Page<Camera>> {
    return this.list<Camera>('cameras', { ordering: 'NameAscending', maxResults: 1000, ...query });
  }

  /** Name a camera and give its user name and password. The server reads make, model, and streams, then records. */
  signInCamera(cameraId: string, details: CameraSignIn): Promise<Camera> {
    return this.request('POST', cameraPath(cameraId) + '/sign-in', { body: details });
  }

  /** Ask the camera itself, now, for its details, the text on its picture, and its clock. Takes a few seconds. */
  getCameraDevice(cameraId: string): Promise<CameraDevice> {
    return this.request('GET', cameraPath(cameraId) + '/device');
  }

  /** Change the text on the camera picture, or set its clock to the time zone of the household. */
  changeCameraDevice(cameraId: string, change: CameraDeviceChange): Promise<CameraDevice> {
    return this.request('PUT', cameraPath(cameraId) + '/device', { body: change });
  }

  /** Save the time zone of the household, and set every camera clock to it. */
  setCameraClocks(timeZone: string): Promise<CameraClockResult[]> {
    return this.request('POST', '/api/v1/cameras/clocks', { body: { TimeZone: timeZone } });
  }

  /** See a camera before it is set up. The user name and password are tried but not saved; empty ones use the stored ones. */
  previewCamera(cameraId: string, details: CameraSignIn = {}): Promise<MediaLink> {
    return this.request('POST', cameraPath(cameraId) + '/preview', { body: { Username: details.Username, Password: details.Password }, timeoutMs: LIVE_TIMEOUT_MS });
  }

  startLive(cameraId: string, quality: 'low' | 'high' = 'low'): Promise<MediaLink> {
    return this.request('POST', cameraPath(cameraId) + '/live', { query: { quality }, timeoutMs: LIVE_TIMEOUT_MS });
  }

  /** Address of a picture taken now. The request must carry the values from headers(). */
  snapshotUrl(cameraId: string): string {
    return this.url(cameraPath(cameraId) + '/snapshot');
  }

  /** Take a picture now. */
  async getSnapshot(cameraId: string, signal?: AbortSignal): Promise<Blob> {
    const response = await this.call(this.snapshotUrl(cameraId), { headers: { ...this.headers(), Accept: 'image/jpeg' }, signal });
    if (!response.ok) {
      if (response.status === 401 && this.options.onUnauthorized) this.options.onUnauthorized();
      throw new ApiError({ status: response.status });
    }
    return response.blob();
  }

  probeCamera(body: unknown): Promise<OnvifProbeResult> {
    return this.request('POST', '/api/v1/cameras/probe', { body });
  }

  testStream(body: unknown): Promise<StreamTestResult> {
    return this.request('POST', '/api/v1/cameras/test', { body });
  }

  // Search for cameras
  getDiscovery(): Promise<DiscoveryStatus> {
    return this.request('GET', '/api/v1/discovery');
  }

  /** Search now. */
  runDiscovery(): Promise<DiscoveryStatus> {
    return this.request('POST', '/api/v1/discovery');
  }

  /** Save the networks to search, such as 192.168.1.0/24, and search them. */
  setDiscoveryNetworks(networks: string[]): Promise<DiscoveryStatus> {
    return this.request('PUT', '/api/v1/discovery/networks', { body: { Networks: networks } });
  }

  // Recorded video
  /** What was recorded between two times, at most 49 hours apart. */
  getTimeline(cameraId: string, from: Date, to: Date, signal?: AbortSignal): Promise<Timeline> {
    return this.request('GET', cameraPath(cameraId) + '/timeline', { query: { fromUtc: from, toUtc: to }, signal });
  }

  /**
   * A playlist from a time on, one hour unless `to` says otherwise and at most two. Status 404 when there is no video. Low
   * quality plays the camera's smaller stream where it was recorded.
   */
  startPlayback(cameraId: string, from: Date, to?: Date | null, signal?: AbortSignal, quality: StreamQuality = 'high'): Promise<Playback> {
    const body = { FromUtc: from.toISOString(), ToUtc: to ? to.toISOString() : null, Quality: quality };
    return this.request('POST', cameraPath(cameraId) + '/playback', { body, signal, timeoutMs: LINK_TIMEOUT_MS });
  }

  /** Like startPlayback, but the playlist grows while the range is still being recorded, at most 10 minutes from now. */
  followPlayback(cameraId: string, from: Date, to: Date, signal?: AbortSignal, quality: StreamQuality = 'high'): Promise<Playback> {
    const body = { FromUtc: from.toISOString(), ToUtc: to.toISOString(), Follow: true, Quality: quality };
    return this.request('POST', cameraPath(cameraId) + '/playback', { body, signal, timeoutMs: LINK_TIMEOUT_MS });
  }

  linkRecording(id: string): Promise<MediaLink> {
    return this.request('POST', '/api/v1/recordings/' + encodeURIComponent(id) + '/link', { timeoutMs: LINK_TIMEOUT_MS });
  }

  /** Delete recorded video that touches a time range. Clips are kept. */
  deleteVideo(cameraId: string, from: Date, to: Date): Promise<{ DeletedCount: number }> {
    return this.request('DELETE', '/api/v1/recordings', { query: { cameraId, fromUtc: from, toUtc: to } });
  }

  // Clips
  listClips(query: Query = {}): Promise<Page<Clip>> {
    return this.list<Clip>('clips', query);
  }

  /** Save part of a recording. The clip is ready once its Status is Ready. */
  createClip(clip: ClipCreate): Promise<Clip> {
    return this.create<Clip>('clips', clip);
  }

  renameClip(id: string, name: string): Promise<Clip> {
    return this.update<Clip>('clips', id, { Name: name });
  }

  linkClip(id: string): Promise<MediaLink> {
    return this.request('POST', '/api/v1/clips/' + encodeURIComponent(id) + '/link', { timeoutMs: LINK_TIMEOUT_MS });
  }

  /** Make a public link to a clip. A clip that is already shared keeps its link. */
  shareClip(id: string): Promise<Clip> {
    return this.request('POST', '/api/v1/clips/' + encodeURIComponent(id) + '/share');
  }

  /** Stop sharing a clip. Its public link stops working at once. */
  unshareClip(id: string): Promise<Clip> {
    return this.request('DELETE', '/api/v1/clips/' + encodeURIComponent(id) + '/share');
  }

  /** Address of the public page of a shared clip, on the address this client talks to. */
  sharePageUrl(shareToken: string): string {
    return this.baseUrl + '/share/' + encodeURIComponent(shareToken);
  }

  /** Open a public link. Needs no sign-in. */
  getSharedClip(key: string, signal?: AbortSignal): Promise<SharedClip> {
    return this.request('GET', '/api/v1/shared/' + encodeURIComponent(key), { auth: false, signal });
  }

  // AI connections
  getAiCatalog(): Promise<AiCatalog> {
    return this.request('GET', '/api/v1/ai/catalog');
  }

  listAiConnections(query: Query = {}): Promise<Page<AiConnection>> {
    return this.list<AiConnection>('ai/connections', { ordering: 'NameAscending', maxResults: 1000, ...query });
  }

  testAiConnection(id: string): Promise<AiTestResult> {
    return this.request('POST', '/api/v1/ai/connections/' + encodeURIComponent(id) + '/test');
  }

  // Alerts
  /** Called by the app after sign-in and when its push token or language changes. Returns this phone's record. */
  registerNotificationDevice(body: NotificationDeviceRegister): Promise<NotificationDevice> {
    return this.request('POST', '/api/v1/notifications/devices/register', { body });
  }

  listNotificationDevices(query: Query = {}): Promise<Page<NotificationDevice>> {
    return this.list<NotificationDevice>('notifications/devices', { ordering: 'NameAscending', ...query });
  }

  getNotificationDevice(id: string): Promise<NotificationDevice> {
    return this.get<NotificationDevice>('notifications/devices', id);
  }

  updateNotificationDevice(id: string, body: NotificationDeviceUpdate): Promise<NotificationDevice> {
    return this.update<NotificationDevice>('notifications/devices', id, body);
  }

  removeNotificationDevice(id: string): Promise<void> {
    return this.remove('notifications/devices', id);
  }

  testNotificationDevice(id: string): Promise<NotificationDelivery> {
    return this.request('POST', '/api/v1/notifications/devices/' + encodeURIComponent(id) + '/test');
  }

  async listNotificationDeviceCameras(id: string, query: Query = {}): Promise<Page<NotificationCamera>> {
    const r = await this.request<EnumerationResult<NotificationCamera>>('GET', '/api/v1/notifications/devices/' + encodeURIComponent(id) + '/cameras', { query: { maxResults: 1000, ...query } });
    return { items: r.Objects || [], totalCount: Number(r.TotalRecords || 0), continuationToken: r.ContinuationToken || null, endOfResults: !!r.EndOfResults };
  }

  listNotificationChannels(query: Query = {}): Promise<Page<NotificationChannel>> {
    return this.list<NotificationChannel>('notifications/channels', { ordering: 'NameAscending', ...query });
  }

  createNotificationChannel(body: NotificationChannelSave): Promise<NotificationChannel> {
    return this.create<NotificationChannel>('notifications/channels', body);
  }

  updateNotificationChannel(id: string, body: NotificationChannelSave): Promise<NotificationChannel> {
    return this.update<NotificationChannel>('notifications/channels', id, body);
  }

  removeNotificationChannel(id: string): Promise<void> {
    return this.remove('notifications/channels', id);
  }

  testNotificationChannel(id: string): Promise<NotificationDelivery> {
    return this.request('POST', '/api/v1/notifications/channels/' + encodeURIComponent(id) + '/test');
  }

  async listNotificationChannelCameras(id: string, query: Query = {}): Promise<Page<NotificationCamera>> {
    const r = await this.request<EnumerationResult<NotificationCamera>>('GET', '/api/v1/notifications/channels/' + encodeURIComponent(id) + '/cameras', { query: { maxResults: 1000, ...query } });
    return { items: r.Objects || [], totalCount: Number(r.TotalRecords || 0), continuationToken: r.ContinuationToken || null, endOfResults: !!r.EndOfResults };
  }

  listNotificationDeliveries(query: Query = {}): Promise<Page<NotificationDelivery>> {
    return this.list<NotificationDelivery>('notifications/deliveries', { ordering: 'CreatedDescending', ...query });
  }

  getRelayStatus(): Promise<RelayStatus> {
    return this.request('GET', '/api/v1/notifications/relay');
  }

  /** Registers this server with the relay. Idempotent. */
  registerRelay(): Promise<RelayStatus> {
    return this.request('POST', '/api/v1/notifications/relay/register');
  }

  /** Tells the relay to forget this server and its phones. */
  forgetRelay(): Promise<RelayStatus> {
    return this.request('DELETE', '/api/v1/notifications/relay/register');
  }

  // Events
  acknowledgeEvent(id: string, acknowledged: boolean): Promise<CameraEvent> {
    return this.request('PUT', '/api/v1/events/' + encodeURIComponent(id) + '/acknowledged', { body: { Acknowledged: acknowledged } });
  }

  getEventSummary<T>(query: Query = {}): Promise<T> {
    return this.request('GET', '/api/v1/events/summary', { query });
  }

  /** Motion per camera and time bucket, for a heatmap. */
  getEventHeatmap(query: EventHeatmapQuery, signal?: AbortSignal): Promise<EventHeatmap> {
    return this.request('GET', '/api/v1/events/heatmap', {
      query: { fromUtc: query.fromUtc, toUtc: query.toUtc, bucketMinutes: query.bucketMinutes, cameraId: query.cameraId || null },
      signal
    });
  }

  /** Motion events, newest first, one page at a time. */
  listMotion(query: Query = {}, signal?: AbortSignal): Promise<Page<CameraEvent>> {
    return this.list<CameraEvent>('events', { maxResults: 24, ...query, eventType: 'Motion', ordering: 'CreatedDescending' }, signal);
  }

  // Settings
  getSettings<T>(): Promise<T> {
    return this.request('GET', '/v1.0/settings');
  }

  updateSettings<T>(settings: unknown): Promise<T> {
    return this.request('PUT', '/v1.0/settings', { body: settings });
  }

  restartServer(): Promise<unknown> {
    return this.request('POST', '/v1.0/restart');
  }

  // Request history
  getRequestHistorySummary<T>(query: Query = {}): Promise<T> {
    return this.request('GET', '/v1.0/api/request-history/summary', { query });
  }

  getRequestHistoryEntry<T>(id: string): Promise<T> {
    return this.request('GET', '/v1.0/api/request-history/' + encodeURIComponent(id));
  }

  deleteRequestHistoryEntry(id: string): Promise<void> {
    return this.request('DELETE', '/v1.0/api/request-history/' + encodeURIComponent(id));
  }

  deleteRequestHistory(query: Query = {}): Promise<{ DeletedCount: number }> {
    return this.request('DELETE', '/v1.0/api/request-history', { query });
  }

  /** Send any request and return the raw response. Used by the API Explorer. */
  executeRaw({ method, path, query = null, headers = {}, body = null, signal, auth = true }: RawRequest): Promise<Response> {
    const base = this.headers(false);
    if (!auth) delete base.Authorization;
    return this.call(this.url(path, query), { method, headers: { ...base, ...headers }, signal, body: body ? body : undefined });
  }
}
