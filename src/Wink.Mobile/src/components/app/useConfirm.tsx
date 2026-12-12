import { useCallback, useState, type ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import { ConfirmDialog } from '@/components/ui';

export interface ConfirmRequest {
  title: string;
  message: string;
  confirmLabel: string;
  danger?: boolean;
  onConfirm: () => void;
}

/** A confirmation dialog driven by a call (`ask({...})`). Render the returned element once in the screen. */
export function useConfirm(): [ReactElement, (request: ConfirmRequest) => void] {
  const { t } = useTranslation();
  const [request, setRequest] = useState<ConfirmRequest | null>(null);
  const ask = useCallback((next: ConfirmRequest) => setRequest(next), []);
  const element = (
    <ConfirmDialog
      testID="confirm"
      open={request !== null}
      title={request?.title ?? ''}
      message={request?.message ?? ''}
      confirmLabel={request?.confirmLabel ?? ''}
      cancelLabel={t('common.cancel')}
      danger={request?.danger}
      onCancel={() => setRequest(null)}
      onConfirm={() => {
        setRequest(null);
        request?.onConfirm();
      }}
    />
  );
  return [element, ask];
}
