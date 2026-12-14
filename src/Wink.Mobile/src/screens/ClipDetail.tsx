import { useCallback, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { Clip } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { ClipBadge } from '@/components/app/badges';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { ShareLinkSheet } from '@/components/app/ShareLinkSheet';
import { useConfirm } from '@/components/app/useConfirm';
import { AppText, Banner, BottomSheet, Button, ErrorState, FormActions, KeyValueRow, ListRow, LoadingState, Screen, Section, TextField } from '@/components/ui';
import { ClipVideo } from '@/components/video/ClipVideo';
import { VideoFrame, VideoMessage } from '@/components/video/VideoFrame';
import { describeError } from '@/data/errors';
import { useAction } from '@/data/useAction';
import { usePolling } from '@/data/usePolling';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { useQuery } from '@/data/useQuery';
import { formatBytes, formatDateTime, formatLength } from '@/i18n/format';
import { saveClipToPhone, shareClip } from '@/lib/saveClip';
import { spacing } from '@/theme/typography';

/** One clip: play it, save it to the phone, share it, rename it, or delete it. */
export function ClipDetail({ id, onChanged, onDeleted }: { id: string; onChanged?: () => void; onDeleted: () => void }) {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { data: clip, error, reload, refresh, setData } = useQuery(useCallback(() => client.get<Clip>('clips', id), [client, id]));
  const [dialog, ask] = useConfirm();
  const action = useAction();
  const [task, setTask] = useState<'save' | 'share' | null>(null);
  const [progress, setProgress] = useState<number | null>(null);
  const [notice, setNotice] = useState<'saved' | 'denied' | null>(null);
  const [renaming, setRenaming] = useState(false);
  const [linking, setLinking] = useState(false);
  usePolling(() => void refresh(), clip?.Status === 'Processing' ? 2000 : null);
  useAutoRefresh('clip', () => void refresh());

  if (!clip) return <Screen>{error ? <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={() => void reload()} /> : <LoadingState label={t('common.loading')} />}</Screen>;

  const send = async (kind: 'save' | 'share') => {
    setNotice(null);
    setTask(kind);
    setProgress(0);
    await action.run(async () => {
      if (kind === 'share') await shareClip(client, clip, setProgress);
      else setNotice((await saveClipToPhone(client, clip, setProgress)) ? 'saved' : 'denied');
    });
    setTask(null);
    setProgress(null);
  };
  const remove = () =>
    ask({
      title: t('mobile.clip.deleteTitle'),
      message: t('mobile.clip.deleteMessage', { name: clip.Name }),
      confirmLabel: t('common.delete'),
      danger: true,
      onConfirm: () =>
        void action.run(async () => {
          await client.remove('clips', clip.Id);
          onDeleted();
        }),
    });

  const ready = clip.Status === 'Ready';
  return (
    <Screen testID="clip">
      <View style={styles.video}>
        <VideoFrame>
          {ready ? <ClipVideo clipId={clip.Id} label={clip.Name} /> : <VideoMessage busy={clip.Status === 'Processing'} icon="alert-circle-outline" text={clip.Status === 'Processing' ? t('mobile.clip.processing') : (clip.StatusMessage ?? t('mobile.clipStatus.Failed'))} />}
        </VideoFrame>
      </View>
      <View style={styles.head}>
        <View style={styles.fill}>
          <AppText variant="heading" accessibilityRole="header" testID="clip-title">
            {clip.Name}
          </AppText>
          <AppText muted>{clip.CameraName}</AppText>
        </View>
        {ready ? null : <ClipBadge status={clip.Status} />}
      </View>
      <ErrorBanner error={action.error} onDismiss={action.clear} />
      {notice ? <Banner testID="clip-notice" tone={notice === 'saved' ? 'info' : 'warning'} title={t(notice === 'saved' ? 'mobile.clip.onPhone' : 'mobile.clip.noAccess')} message={notice === 'denied' ? t('mobile.clip.noAccessHelp') : undefined} onDismiss={() => setNotice(null)} dismissLabel={t('common.dismiss')} /> : null}
      <View style={styles.actions}>
        <Button testID="clip-to-phone" label={t('mobile.clip.toPhone')} icon="download-outline" onPress={() => void send('save')} disabled={!ready || action.busy} busy={task === 'save'} style={styles.action} />
        <Button testID="clip-share" label={t('mobile.clip.share')} icon="share-outline" variant="secondary" onPress={() => void send('share')} disabled={!ready || action.busy} busy={task === 'share'} style={styles.action} />
      </View>
      {task && progress !== null && progress < 1 ? (
        <AppText testID="clip-progress" variant="caption" muted accessibilityLiveRegion="polite" style={styles.progress}>
          {t('mobile.clip.downloading', { percent: Math.round(progress * 100), size: formatBytes(clip.SizeBytes, i18n.language) })}
        </AppText>
      ) : null}
      <Section>
        <KeyValueRow label={t('mobile.clip.start')} value={formatDateTime(clip.StartUtc, i18n.language)} />
        <KeyValueRow label={t('events.length')} value={formatLength(clip.DurationMs)} />
        <KeyValueRow label={t('mobile.clip.size')} value={ready ? formatBytes(clip.SizeBytes, i18n.language) : null} />
        <KeyValueRow label={t('mobile.clip.kept')} value={clip.ExpiresUtc ? t('mobile.clip.until', { time: formatDateTime(clip.ExpiresUtc, i18n.language) }) : t('mobile.server.forGood')} />
        <ListRow
          testID="clip-public-link"
          icon="link-outline"
          title={t(clip.ShareToken ? 'clips.shareLink' : 'footage.shareLink')}
          subtitle={clip.ShareToken ? t('clips.sharedHelp') : undefined}
          accessory={clip.ShareToken ? <AppText variant="caption">{t('clips.shared')}</AppText> : undefined}
          onPress={clip.Status === 'Failed' ? undefined : () => setLinking(true)}
        />
        <ListRow testID="clip-rename" icon="create-outline" title={t('mobile.clip.rename')} onPress={() => setRenaming(true)} />
        <ListRow testID="clip-delete" icon="trash-outline" title={t('common.delete')} destructive onPress={remove} />
      </Section>
      {renaming ? (
        <RenameClipSheet
          clip={clip}
          onClose={() => setRenaming(false)}
          onRenamed={(next) => {
            setData(next);
            onChanged?.();
          }}
        />
      ) : null}
      {linking ? (
        <ShareLinkSheet
          clip={clip}
          onClose={() => setLinking(false)}
          onChange={(next) => {
            setData(next);
            onChanged?.();
          }}
        />
      ) : null}
      {dialog}
    </Screen>
  );
}

/** A sheet that renames a clip. */
export function RenameClipSheet({ clip, onClose, onRenamed }: { clip: Clip; onClose: () => void; onRenamed: (clip: Clip) => void }) {
  const { t } = useTranslation();
  const client = useClient();
  const { busy, error, run, clear } = useAction();
  const [name, setName] = useState(clip.Name);
  const save = async () => {
    if (await run(async () => onRenamed(await client.renameClip(clip.Id, name.trim())))) onClose();
  };
  return (
    <BottomSheet
      open
      title={t('mobile.clip.rename')}
      onClose={onClose}
      closeLabel={t('common.close')}
      footer={
        <FormActions>
          <Button label={t('common.cancel')} variant="ghost" onPress={onClose} />
          <Button testID="rename-save" label={t('common.save')} onPress={() => void save()} busy={busy} disabled={!name.trim()} />
        </FormActions>
      }
    >
      <ErrorBanner error={error} onDismiss={clear} />
      <TextField testID="rename-name" label={t('form.name')} value={name} onChangeText={setName} maxLength={128} autoFocus onSubmitEditing={() => name.trim() && void save()} />
    </BottomSheet>
  );
}

const styles = StyleSheet.create({
  video: { marginTop: -spacing.lg },
  head: { flexDirection: 'row', flexWrap: 'wrap', alignItems: 'center', gap: spacing.md, padding: spacing.lg },
  fill: { flex: 1, minWidth: 180 },
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm, paddingHorizontal: spacing.lg, marginBottom: spacing.lg },
  action: { flexGrow: 1, flexBasis: 150 },
  progress: { textAlign: 'center', marginTop: -spacing.sm, marginBottom: spacing.md, paddingHorizontal: spacing.lg },
});
