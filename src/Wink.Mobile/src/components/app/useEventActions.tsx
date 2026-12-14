import { useCallback, type ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import type { CameraEvent } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import type { SheetAction, SwipeAction } from '@/components/ui';
import { useHome } from '@/data/HomeContext';
import { useAction } from '@/data/useAction';
import { useConfirm } from './useConfirm';

/** What the event actions offer, for a swipe or a sheet. */
export interface EventActions {
  /** View, mark reviewed or not, and delete, as swipe buttons. */
  swipe: (event: CameraEvent) => SwipeAction[];
  /** The same, as the actions of a sheet. */
  sheet: (event: CameraEvent) => SheetAction[];
  /** The delete confirmation; render it once. */
  dialog: ReactElement;
  error: unknown;
  clearError: () => void;
}

/**
 * View, review, and delete for events in a list. `onChanged` gets the event after a review, or null with its id after a
 * delete.
 */
export function useEventActions(onView: (id: string) => void, onChanged: (event: CameraEvent | null, id: string) => void): EventActions {
  const { t } = useTranslation();
  const client = useClient();
  const { refresh } = useHome();
  const action = useAction();
  const [dialog, ask] = useConfirm();
  const { run } = action;

  const review = useCallback(
    (event: CameraEvent) =>
      void run(async () => {
        onChanged(await client.acknowledgeEvent(event.Id, !event.Acknowledged), event.Id);
        void refresh();
      }),
    [run, client, onChanged, refresh]
  );
  const remove = useCallback(
    (event: CameraEvent) =>
      ask({
        title: t('mobile.events.deleteTitle'),
        message: t('events.deleteHelp'),
        confirmLabel: t('common.delete'),
        danger: true,
        onConfirm: () =>
          void run(async () => {
            await client.remove('events', event.Id);
            onChanged(null, event.Id);
            void refresh();
          }),
      }),
    [ask, t, run, client, onChanged, refresh]
  );

  const reviewLabel = (event: CameraEvent) => t(event.Acknowledged ? 'mobile.events.unreview' : 'mobile.events.review');
  return {
    swipe: (event) => [
      { name: 'view', label: t('common.view'), icon: 'eye-outline', color: 'info', onPress: () => onView(event.Id), testID: 'event-row-view' },
      { name: 'review', label: reviewLabel(event), icon: event.Acknowledged ? 'arrow-undo-outline' : 'checkmark', onPress: () => review(event), testID: 'event-row-review' },
      { name: 'delete', label: t('common.delete'), icon: 'trash-outline', danger: true, onPress: () => remove(event), testID: 'event-row-delete' },
    ],
    sheet: (event) => [
      { key: 'view', label: t('common.view'), icon: 'eye-outline', onPress: () => onView(event.Id) },
      { key: 'review', label: t(event.Acknowledged ? 'events.unreview' : 'events.review'), icon: event.Acknowledged ? 'arrow-undo-outline' : 'checkmark', onPress: () => review(event) },
      { key: 'delete', label: t('common.delete'), icon: 'trash-outline', danger: true, onPress: () => remove(event) },
    ],
    dialog,
    error: action.error,
    clearError: action.clear,
  };
}
