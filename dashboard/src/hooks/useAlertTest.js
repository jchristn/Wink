import { useCallback } from 'react';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { describeError } from '../utils/errors';
import { deliveryReason } from '../utils/alerts';

/**
 * Sends a test alert to a phone or a channel and says in a toast whether it arrived. `send` returns the delivery, and
 * `after` runs either way, because the target's last alert changes.
 */
export function useAlertTest(send, after = () => {}) {
  const { t, locale } = useLocale();
  const { notify } = useToast();
  return useCallback(
    async (target) => {
      // A test can take several seconds when the relay or a channel is slow, so say at once that it is on its way.
      notify('info', 'alerts.testSending', { name: target.Name });
      try {
        const delivery = await send(target);
        if (delivery && delivery.Outcome === 'Delivered') notify('success', 'alerts.testSent', { name: target.Name });
        else {
          const outcome = delivery ? t('alerts.outcomes.' + delivery.Outcome, { defaultValue: delivery.Outcome }) : t('common.unknown');
          notify('error', 'alerts.testNotSent', { name: target.Name, outcome }, deliveryReason(t, locale, delivery) || null);
        }
      } catch (err) {
        notify('error', 'alerts.testFailed', { name: target.Name }, describeError(t, err));
      } finally {
        after();
      }
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [send, notify, t, locale]
  );
}

export default useAlertTest;
