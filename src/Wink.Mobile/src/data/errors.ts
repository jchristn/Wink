import type { TFunction } from 'i18next';
import { ApiError } from '@dashboard/shared/client';

const KEYS: Record<number, string> = {
  400: 'errors.badRequest',
  401: 'errors.unauthorized',
  404: 'errors.notFound',
  409: 'errors.conflict',
  422: 'errors.unprocessable',
  429: 'errors.tooManyRequests',
  502: 'errors.badGateway',
  504: 'errors.timeout',
};

/** A translated message for a failed request. */
export function describeError(t: TFunction, err: unknown): string {
  if (!(err instanceof ApiError)) return t('mobile.error.generic');
  if (err.network) return t('errors.network');
  const key = KEYS[err.status] ?? (err.status >= 500 ? 'errors.server' : 'errors.unknown');
  return t(key, { status: err.status });
}

/** What the server said about a failure, when it adds something to the translated message. */
export function serverDetail(err: unknown): string | null {
  if (!(err instanceof ApiError) || err.network || /^HTTP \d+$/.test(err.message)) return null;
  return [err.message, ...err.details].filter(Boolean).join(' ');
}
