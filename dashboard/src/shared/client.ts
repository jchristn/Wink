// Wink API client, shared by the dashboard and the mobile app. It uses only fetch and URLSearchParams.
import type {
  Camera,
  CameraEvent,
  EnumerationResult,
  Health,
  MediaLink,
  Overview,
  Page,
  Principal,
  Query,
  Recording,
  SignInDetails,
  TokenResponse
} from './types';

export const DEFAULT_SERVER_URL = 'http://127.0.0.1:8800';

/** Kinds of records with the same list, read, create, update, and delete routes. */
export type Collection = 'cameras' | 'recordings' | 'events' | 'users' | 'credentials' | 'sessions' | 'roles' | 'permissions' | 'assignments' | 'audit' | 'tenants';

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

export interface ClientOptions {
  fetchImpl?: typeof fetch;
  locale?: string | null;
  tenantId?: string | null;
  /** Called when the server rejects the session token. */
  onUnauthorized?: () => void;
}

interface SendOptions {
  query?: Query | null;
  body?: unknown;
  headers?: Record<string, string>;
  signal?: AbortSignal;
  auth?: boolean;
}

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
  mediaUrl(link: MediaLink | string): string {
    return this.baseUrl + (typeof link === 'string' ? link : link.Url);
  }

  headers(withBody = false): Record<string, string> {
    const headers: Record<string, string> = { Accept: 'application/json' };
    if (withBody) headers['Content-Type'] = 'application/json';
    if (this.token) headers.Authorization = 'Bearer ' + this.token;
    if (this.options.tenantId) headers['x-tenant-guid'] = this.options.tenantId;
    if (this.options.locale) headers['Accept-Language'] = this.options.locale;
    return headers;
  }

  private async call(url: string, init: RequestInit): Promise<Response> {
    const run = this.options.fetchImpl || fetch;
    try {
      return await run(url, init);
    } catch (err) {
      if (err instanceof Error && err.name === 'AbortError') throw err;
      throw new ApiError({ network: true, message: err instanceof Error ? err.message : 'Network error' });
    }
  }

  async request<T>(method: string, path: string, { query = null, body, headers = {}, signal, auth = true }: SendOptions = {}): Promise<T> {
    const hasBody = body !== undefined && body !== null;
    const all = { ...this.headers(hasBody), ...headers };
    if (!auth) {
      delete all.Authorization;
      delete all['x-tenant-guid'];
    }
    const response = await this.call(this.url(path, query), { method, headers: all, signal, body: hasBody ? JSON.stringify(body) : undefined });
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
  signIn({ email, password, tenantId }: SignInDetails): Promise<TokenResponse> {
    return this.request('POST', '/v1.0/token', { auth: false, body: { Email: email, Password: password, TenantId: tenantId || null } });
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

  changePassword(currentPassword: string, newPassword: string): Promise<void> {
    return this.request('POST', '/v1.0/token/password', { body: { CurrentPassword: currentPassword, NewPassword: newPassword } });
  }

  // System
  getHealth(): Promise<Health> {
    return this.request('GET', '/v1.0/api/health', { auth: false });
  }

  getServerInfo<T>(): Promise<T> {
    return this.request('GET', '/v1.0/api/server-info');
  }

  getOverview(): Promise<Overview> {
    return this.request('GET', '/api/v1/overview');
  }

  getOpenApiSpec(): Promise<unknown> {
    return this.request('GET', '/openapi.json', { auth: false });
  }

  // Records
  async list<T>(collection: Collection | 'request-history', query: Query = {}): Promise<Page<T>> {
    const path = collection === 'request-history' ? '/v1.0/api/request-history' : '/api/v1/' + collection;
    const r = await this.request<EnumerationResult<T>>('GET', path, { query });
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

  startLive(cameraId: string, quality: 'low' | 'high' = 'low'): Promise<MediaLink> {
    return this.request('POST', '/api/v1/cameras/' + encodeURIComponent(cameraId) + '/live', { query: { quality } });
  }

  discoverCameras<T>(): Promise<EnumerationResult<T>> {
    return this.request('POST', '/api/v1/cameras/discover');
  }

  probeCamera<T>(body: unknown): Promise<T> {
    return this.request('POST', '/api/v1/cameras/probe', { body });
  }

  testStream<T>(body: unknown): Promise<T> {
    return this.request('POST', '/api/v1/cameras/test', { body });
  }

  // Recordings
  linkRecording(id: string): Promise<MediaLink> {
    return this.request('POST', '/api/v1/recordings/' + encodeURIComponent(id) + '/link');
  }

  protectRecording(id: string, isProtected: boolean): Promise<Recording> {
    return this.request('PUT', '/api/v1/recordings/' + encodeURIComponent(id) + '/protected', { body: { IsProtected: isProtected } });
  }

  // Events
  acknowledgeEvent(id: string, acknowledged: boolean): Promise<CameraEvent> {
    return this.request('PUT', '/api/v1/events/' + encodeURIComponent(id) + '/acknowledged', { body: { Acknowledged: acknowledged } });
  }

  getEventSummary<T>(query: Query = {}): Promise<T> {
    return this.request('GET', '/api/v1/events/summary', { query });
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
    if (!auth) {
      delete base.Authorization;
      delete base['x-tenant-guid'];
    }
    return this.call(this.url(path, query), { method, headers: { ...base, ...headers }, signal, body: body ? body : undefined });
  }
}
