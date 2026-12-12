import { useTranslation } from 'react-i18next';
import { ApiError } from '@dashboard/shared/client';
import { Banner } from '@/components/ui';
import { describeError, serverDetail } from '@/data/errors';

/**
 * A failed request, with what the server said about it. Nothing without an error. `refusal` is the title when the server
 * answered, for a request that has a clearer way to say what did not work.
 */
export function ErrorBanner({ error, refusal, onDismiss, onRetry }: { error: unknown; refusal?: string; onDismiss?: () => void; onRetry?: () => void }) {
  const { t } = useTranslation();
  if (!error) return null;
  return (
    <Banner
      testID="error"
      tone="danger"
      title={refusal && error instanceof ApiError && !error.network ? refusal : describeError(t, error)}
      message={serverDetail(error) ?? undefined}
      onDismiss={onDismiss}
      dismissLabel={t('common.dismiss')}
      actionLabel={onRetry ? t('common.retry') : undefined}
      onAction={onRetry}
    />
  );
}
