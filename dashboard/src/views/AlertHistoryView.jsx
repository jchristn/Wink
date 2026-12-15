import { useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatDuration, formatNumber } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import StatusBadge from '../components/StatusBadge';
import EventModal from '../components/EventModal';
import { JsonViewerModal } from '../components/JsonViewer';
import useCameras from '../hooks/useCameras';
import { describeError } from '../utils/errors';
import useRemote from '../hooks/useRemote';
import { OUTCOMES, OUTCOME_TONES, deliveryReason, householdZone } from '../utils/alerts';

/** Every alert sent, or not sent, to a phone or a channel, newest first. A row with an event opens it. */
function AlertHistoryView() {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const { cameras, nameOf } = useCameras();
  const [event, setEvent] = useState(null);
  const [json, setJson] = useState(null);
  // The end of a pause or of quiet hours is shown in the household time zone, as the phone's quiet hours are set in it.
  const zone = householdZone(useRemote(() => apiClient.getSettings(), [apiClient]).data);

  const openEvent = async (delivery) => {
    try {
      setEvent(await apiClient.get('events', delivery.EventId));
    } catch (err) {
      notify('error', 'alerts.history.eventGone', {}, describeError(t, err));
    }
  };

  const review = async (e) => {
    const next = await apiClient.acknowledgeEvent(e.Id, !e.Acknowledged);
    setEvent((open) => (open ? next : null));
  };

  return (
    <ResourceView
      collection="notifications/deliveries"
      title={t('alerts.history.title')}
      summary={t('alerts.history.summary')}
      operations={{}}
      searchable={false}
      ordered={false}
      refresh={30}
      onOpen={(d) => (d.EventId ? openEvent(d) : setJson(d))}
      emptyTitle={t('alerts.history.emptyTitle')}
      emptyMessage={t('alerts.history.emptyMessage')}
      filters={[
        { name: 'outcome', label: t('alerts.history.outcome'), options: OUTCOMES.map((o) => ({ value: o, label: t('alerts.outcomes.' + o) })) },
        { name: 'cameraId', label: t('cameras.camera'), options: cameras.map((c) => ({ value: c.Id, label: c.Name })) },
        { name: 'createdAfterUtc', label: t('filters.from'), type: 'datetime' },
        { name: 'createdBeforeUtc', label: t('filters.to'), type: 'datetime' }
      ]}
      columns={[
        { key: 'CreatedUtc', label: t('events.time'), pinned: true, nowrap: true, render: (d) => formatDateTime(d.CreatedUtc, locale, { dateStyle: 'short', timeStyle: 'medium' }) },
        { key: 'EventType', label: t('alerts.history.what'), nowrap: true, render: (d) => t('alerts.eventTypes.' + d.EventType) },
        { key: 'CameraName', label: t('cameras.camera'), render: (d) => d.CameraName || (d.CameraId ? nameOf(d.CameraId) : '') },
        { key: 'TargetName', label: t('alerts.history.sentTo'), render: (d) => d.TargetName || d.TargetId },
        { key: 'Sender', label: t('alerts.history.via'), nowrap: true, render: (d) => t('alerts.senders.' + d.Sender) },
        { key: 'Outcome', label: t('alerts.history.outcome'), render: (d) => <StatusBadge tone={OUTCOME_TONES[d.Outcome] || 'neutral'} label={t('alerts.outcomes.' + d.Outcome, { defaultValue: d.Outcome })} /> },
        {
          key: 'Error',
          label: t('alerts.history.error'),
          render: (d) => {
            const text = deliveryReason(t, locale, d, zone);
            return text ? (
              <span className="alert-reason" title={d.Error && d.Error !== text ? d.Error : text}>
                {text}
              </span>
            ) : (
              ''
            );
          }
        },
        { key: 'Attempts', label: t('alerts.history.attempts'), align: 'right', defaultHidden: true, render: (d) => formatNumber(d.Attempts, locale) },
        { key: 'DurationMs', label: t('alerts.history.duration'), align: 'right', nowrap: true, defaultHidden: true, render: (d) => formatDuration(d.DurationMs, locale) },
        { key: 'StatusCode', label: t('alerts.history.statusCode'), defaultHidden: true, render: (d) => (d.StatusCode ? <StatusBadge kind="http" value={d.StatusCode} /> : '') }
      ]}
      extraActions={(d) => [{ id: 'event', label: t('alerts.history.openEvent'), icon: 'eye', hidden: !d.EventId, onClick: () => openEvent(d) }]}
    >
      <EventModal event={event} cameraName={event ? nameOf(event.CameraId) : ''} onClose={() => setEvent(null)} onReview={review} />
      <JsonViewerModal open={!!json} onClose={() => setJson(null)} title={t('alerts.history.title')} subtitle={json && json.Id} value={json} filename={json ? json.Id + '.json' : null} />
    </ResourceView>
  );
}

export default AlertHistoryView;
