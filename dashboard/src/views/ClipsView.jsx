import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatBytes, formatDateTime, formatLength, formatRelativeTime, formatSpan } from '../i18n/formatters';
import ResourceView from '../components/ResourceView';
import Modal from '../components/Modal';
import Icon from '../components/Icon';
import StatusBadge from '../components/StatusBadge';
import ShareClipModal from '../components/ShareClipModal';
import { ClipPlayer } from '../components/VideoPlayer';
import useCameras from '../hooks/useCameras';
import useRemote from '../hooks/useRemote';
import { footagePath } from '../routes';
import { downloadClip } from '../utils/clips';
import { describeError } from '../utils/errors';

const TONES = { Processing: 'info', Ready: 'success', Failed: 'danger' };
const STATUSES = ['Ready', 'Processing', 'Failed'];
const BUSY_MS = 2000;
const IDLE_MS = 30000;

/** Saved clips: watch, rename, download, share, and delete. */
function ClipsView() {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const { cameras } = useCameras();
  const info = useRemote(() => apiClient.getServerInfo(), [apiClient]).data;
  const [playing, setPlaying] = useState(null);
  const [sharing, setSharing] = useState(null);
  // Sharing changes a clip: the list shows the change at once, before it loads again.
  const [shared, setShared] = useState({});
  const withShare = (c) => (c.Id in shared ? { ...c, ShareToken: shared[c.Id] } : c);
  const changed = (clip) => setShared((all) => ({ ...all, [clip.Id]: clip.ShareToken || null }));

  const download = async (clip) => {
    try {
      await downloadClip(apiClient, clip.Id);
    } catch (err) {
      notify('error', 'form.failed', {}, describeError(t, err));
    }
  };
  const kept = info ? (info.ClipRetentionDays ? t('storage.clipsKept', { time: formatSpan(info.ClipRetentionDays * 24, locale) }) : t('storage.clipsKeptForGood')) : '';

  return (
    <ResourceView
      collection="clips"
      title={t('nav.clips')}
      summary={[t('clips.summary'), kept].filter(Boolean).join(' ')}
      operations={{ update: true, remove: true }}
      refreshMs={(clips) => (clips.some((c) => c.Status === 'Processing') ? BUSY_MS : IDLE_MS)}
      emptyTitle={t('clips.none')}
      emptyMessage={t('clips.noneHelp')}
      editLabel={t('clips.rename')}
      deleteMessage={t('clips.deleteHelp')}
      onOpen={(clip) => clip.Status === 'Ready' && setPlaying(clip)}
      fields={[{ name: 'Name', label: t('form.name'), required: true, wide: true }]}
      toBody={(v) => ({ Name: v.Name.trim() })}
      headerActions={
        <Link to="/dashboard/footage" className="button button-primary">
          <Icon name="scissors" />
          {t('clips.make')}
        </Link>
      }
      filters={[
        { name: 'cameraId', label: t('cameras.camera'), options: cameras.map((c) => ({ value: c.Id, label: c.Name })) },
        { name: 'status', label: t('cameras.status'), options: STATUSES.map((s) => ({ value: s, label: t('enums.clipStatus.' + s) })) }
      ]}
      columns={[
        {
          key: 'Name',
          label: t('form.name'),
          pinned: true,
          render: (c) => (
            <span className="clip-name">
              <button type="button" className="clip-play" onClick={() => setPlaying(c)} disabled={c.Status !== 'Ready'} aria-label={t('clips.playNamed', { name: c.Name })} title={t('clips.play')}>
                {c.Status === 'Processing' ? <span className="spinner" aria-hidden="true" /> : <Icon name={c.Status === 'Failed' ? 'alert' : 'play'} />}
              </button>
              <span>
                <strong>{c.Name}</strong>
                {withShare(c).ShareToken ? (
                  <span className="clip-shared" title={t('clips.sharedHelp')}>
                    <Icon name="share" size={14} />
                    {t('clips.shared')}
                  </span>
                ) : null}
                {c.Status === 'Failed' ? <span className="text-danger clip-error">{c.StatusMessage || t('clips.failed')}</span> : null}
              </span>
            </span>
          )
        },
        { key: 'CameraId', label: t('cameras.camera'), pinned: true, render: (c) => c.CameraName },
        { key: 'StartUtc', label: t('clips.recorded'), nowrap: true, render: (c) => formatDateTime(c.StartUtc, locale, { dateStyle: 'medium', timeStyle: 'medium' }) },
        { key: 'DurationMs', label: t('clips.length'), align: 'right', nowrap: true, render: (c) => formatLength(c.DurationMs || new Date(c.EndUtc) - new Date(c.StartUtc), locale) },
        { key: 'SizeBytes', label: t('clips.size'), align: 'right', nowrap: true, render: (c) => (c.SizeBytes ? formatBytes(c.SizeBytes, locale) : '') },
        { key: 'ExpiresUtc', label: t('clips.expires'), nowrap: true, render: (c) => (c.ExpiresUtc ? <span title={formatDateTime(c.ExpiresUtc, locale)}>{formatRelativeTime(c.ExpiresUtc, locale)}</span> : t('common.never')) },
        { key: 'CreatedBy', label: t('clips.savedBy'), defaultHidden: true },
        { key: 'Status', label: t('cameras.status'), render: (c) => <StatusBadge tone={TONES[c.Status]} label={t('enums.clipStatus.' + c.Status)} /> }
      ]}
      extraActions={(c) => [
        { id: 'play', label: t('clips.play'), icon: 'play', disabled: c.Status !== 'Ready', onClick: () => setPlaying(c) },
        { id: 'download', label: t('clips.download'), icon: 'download', disabled: c.Status !== 'Ready', onClick: () => download(c) },
        { id: 'share', label: withShare(c).ShareToken ? t('clips.shareLink') : t('clips.share'), icon: 'share', disabled: c.Status === 'Failed', onClick: () => setSharing(withShare(c)) }
      ]}
    >
      <Modal
        open={!!playing}
        onClose={() => setPlaying(null)}
        title={playing ? playing.Name : ''}
        subtitle={playing && playing.CameraName + ', ' + formatDateTime(playing.StartUtc, locale)}
        size="xl"
        footer={
          playing ? (
            <>
              <Link to={footagePath(playing.CameraId, playing.StartUtc)} className="button button-secondary">
                <Icon name="history" />
                {t('clips.openFootage')}
              </Link>
              <button type="button" className="button button-secondary" onClick={() => setSharing(withShare(playing))}>
                <Icon name="share" />
                {t('clips.share')}
              </button>
              <button type="button" className="button button-primary" onClick={() => download(playing)}>
                <Icon name="download" />
                {t('clips.download')}
              </button>
            </>
          ) : null
        }
      >
        {playing ? <ClipPlayer clipId={playing.Id} label={playing.Name} /> : null}
      </Modal>
      <ShareClipModal clip={sharing} onClose={() => setSharing(null)} onChange={changed} />
    </ResourceView>
  );
}

export default ClipsView;
