import { useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatDateTime, formatDuration } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import PageHeader from '../components/PageHeader';
import EventPictures from '../components/EventPictures';
import EventModal from '../components/EventModal';
import StatusBadge from '../components/StatusBadge';
import Icon from '../components/Icon';
import useCameras from '../hooks/useCameras';
import { footagePath } from '../routes';
import { describeError } from '../utils/errors';

const TYPES = ['Motion', 'CameraOffline', 'CameraOnline', 'CameraDiscovered'];

/** Table or Pictures: the layout lives in the address, and switching starts the other layout without filters. */
function LayoutSwitch({ pictures, onChange }) {
  const { t } = useLocale();
  return (
    <div className="segmented" role="group" aria-label={t('events.layout')}>
      {['table', 'pictures'].map((id) => (
        <button key={id} type="button" className={'segment' + ((id === 'pictures') === pictures ? ' active' : '')} aria-pressed={(id === 'pictures') === pictures} onClick={() => onChange(id)}>
          {t('events.layouts.' + id)}
        </button>
      ))}
    </div>
  );
}

/** Motion and connection events, newest first, with review: as a table, or motion as pictures. */
function EventsView() {
  const { t, locale } = useLocale();
  const navigate = useNavigate();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const { cameras, nameOf } = useCameras();
  const [open, setOpen] = useState(null);
  const [version, setVersion] = useState(0);
  const [search, setSearch] = useSearchParams();
  const pictures = search.get('layout') === 'pictures';
  const layout = <LayoutSwitch pictures={pictures} onChange={(id) => setSearch(id === 'pictures' ? { layout: 'pictures' } : {}, { replace: true })} />;

  const review = async (event) => {
    try {
      const next = await apiClient.acknowledgeEvent(event.Id, !event.Acknowledged);
      setOpen((o) => (o ? next : null));
      setVersion((v) => v + 1);
    } catch (err) {
      notify('error', 'form.failed', {}, describeError(t, err));
    }
  };

  const reviewAll = async (rows) => {
    const open = rows.filter((e) => !e.Acknowledged);
    try {
      await Promise.all(open.map((e) => apiClient.acknowledgeEvent(e.Id, true)));
      notify('success', 'events.reviewedCount', { count: open.length });
    } catch (err) {
      notify('error', 'form.failed', {}, describeError(t, err));
    }
    setVersion((v) => v + 1);
  };

  if (pictures) {
    return (
      <div className="view">
        <PageHeader title={t('nav.events')} summary={t('events.picturesSummary')} actions={layout} refresh={15} />
        <EventPictures />
      </div>
    );
  }

  return (
    <ResourceView
      collection="events"
      title={t('nav.events')}
      summary={t('events.summary')}
      operations={{ remove: true }}
      ordered={false}
      refresh={15}
      headerActions={layout}
      bulkExtra={(rows) => (
        <button type="button" className="button button-secondary button-sm" disabled={!rows.some((e) => !e.Acknowledged)} onClick={() => reviewAll(rows)}>
          <Icon name="check" />
          {t('events.reviewSelected')}
        </button>
      )}
      version={version}
      nameOf={(e) => nameOf(e.CameraId) + ', ' + formatDateTime(e.StartUtc, locale, { dateStyle: 'short', timeStyle: 'medium' })}
      onOpen={setOpen}
      deleteMessage={t('events.deleteHelp')}
      rowClassName={(e) => (e.Acknowledged ? '' : 'row-unreviewed')}
      filters={[
        { name: 'cameraId', label: t('cameras.camera'), options: cameras.map((c) => ({ value: c.Id, label: c.Name })) },
        { name: 'eventType', label: t('events.type'), options: TYPES.map((x) => ({ value: x, label: t('enums.eventType.' + x) })) },
        {
          name: 'acknowledged',
          label: t('events.reviewed'),
          options: [
            { value: 'true', label: t('common.yes') },
            { value: 'false', label: t('common.no') }
          ]
        },
        { name: 'fromUtc', label: t('filters.from'), type: 'datetime' },
        { name: 'toUtc', label: t('filters.to'), type: 'datetime' }
      ]}
      columns={[
        {
          key: 'snapshot',
          label: t('events.snapshot'),
          pinned: true,
          className: 'cell-thumb',
          render: (e) => (e.SnapshotUrl ? <img className="event-thumb" src={apiClient.mediaUrl(e.SnapshotUrl)} alt="" loading="lazy" /> : <span className="event-thumb event-thumb-empty"><Icon name="video" /></span>)
        },
        { key: 'StartUtc', label: t('events.time'), pinned: true, nowrap: true, render: (e) => formatDateTime(e.StartUtc, locale, { dateStyle: 'short', timeStyle: 'medium' }) },
        { key: 'CameraId', label: t('cameras.camera'), pinned: true, render: (e) => nameOf(e.CameraId) },
        { key: 'EventType', label: t('events.type'), render: (e) => <StatusBadge tone={e.EventType === 'CameraOffline' ? 'danger' : e.EventType === 'Motion' ? 'warning' : 'success'} label={t('enums.eventType.' + e.EventType)} /> },
        { key: 'Summary', label: t('events.description'), render: (e) => e.Summary || '' },
        { key: 'length', label: t('events.length'), nowrap: true, render: (e) => (e.EndUtc === e.StartUtc ? '' : e.EndUtc ? formatDuration(new Date(e.EndUtc) - new Date(e.StartUtc), locale) : t('events.ongoing')) },
        { key: 'Acknowledged', label: t('events.reviewed'), render: (e) => <StatusBadge kind="bool" value={e.Acknowledged} /> }
      ]}
      extraActions={(e) => [
        { id: 'view', label: t('common.view'), icon: 'eye', onClick: () => setOpen(e) },
        { id: 'watch', label: t('events.watch'), icon: 'history', hidden: e.EventType === 'CameraDiscovered', onClick: () => navigate(footagePath(e.CameraId, e.StartUtc, e.Id)) },
        { id: 'review', label: e.Acknowledged ? t('events.unreview') : t('events.review'), icon: 'check', onClick: () => review(e) }
      ]}
    >
      <EventModal event={open} cameraName={open ? nameOf(open.CameraId) : ''} onClose={() => setOpen(null)} onReview={review} />
    </ResourceView>
  );
}

export default EventsView;
