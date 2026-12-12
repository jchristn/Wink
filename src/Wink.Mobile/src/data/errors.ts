import type { TFunction } from 'i18next';
import { ApiError } from '@dashboard/shared/client';

const KEYS: Record<number, string> = { 401: 'errors.unauthorized', 403: 'errors.forbidden', 404: 'errors.notFound', 409: 'errors.conflict', 429: 'errors.tooManyRequests', 502: 'errors.badGateway', 504: 'errors.timeout' };

/** A translated message for a failed request. */
export function describeError(t: TFunction, err: unknown): string {
  if (!(err instanceof ApiError)) return t('errors.unknown', { status: '' });
  if (err.network) return t('errors.network');
  const key = KEYS[err.status] ?? (err.status >= 500 ? 'errors.server' : 'errors.unknown');
  return t(key, { status: err.status });
}
