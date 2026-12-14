import { router } from 'expo-router';
import { useCallback, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { Clip } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { ClipBadge } from '@/components/app/badges';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { PagedList } from '@/components/app/PagedList';
import { useConfirm } from '@/components/app/useConfirm';
import { AppText, EmptyState, SplitView, SwipeRow } from '@/components/ui';
import { useAction } from '@/data/useAction';
import { useFocusRefresh } from '@/data/useFocusRefresh';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { usePagedList } from '@/data/usePagedList';
import { usePolling } from '@/data/usePolling';
import { formatDateTime, formatLength, joinIsolated } from '@/i18n/format';
import { useSelection } from '@/navigation/useSelection';
import { ClipDetail, RenameClipSheet } from './ClipDetail';

const routeFor = (id: string) => ({ pathname: '/clip/[id]' as const, params: { id } });
const PROCESSING_MS = 3000;

/** Parts of recordings that people saved. Swipe a clip to rename or delete it. */
export function ClipsScreen() {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const list = usePagedList<Clip>('clips', useMemo(() => ({}), []));
  const { selectedId, select, clear, split } = useSelection(routeFor);
  const action = useAction();
  const [dialog, ask] = useConfirm();
  const [renaming, setRenaming] = useState<Clip | null>(null);
  useFocusRefresh(list.refresh);
  useAutoRefresh('clips', () => void list.refresh());
  usePolling(list.refresh, list.items.some((c) => c.Status === 'Processing') ? PROCESSING_MS : null);

  const { run } = action;
  const { refresh } = list;
  const remove = useCallback(
    (clip: Clip) =>
      ask({
        title: t('mobile.clip.deleteTitle'),
        message: t('mobile.clip.deleteMessage', { name: clip.Name }),
        confirmLabel: t('common.delete'),
        danger: true,
        onConfirm: () =>
          void run(async () => {
            await client.remove('clips', clip.Id);
            if (clip.Id === selectedId) clear();
            refresh();
          }),
      }),
    [ask, t, run, client, selectedId, clear, refresh]
  );

  const renderItem = useCallback(
    ({ item }: { item: Clip }) => {
      const when = formatDateTime(item.StartUtc, i18n.language);
      const length = formatLength(item.DurationMs);
      const ready = item.Status === 'Ready';
      return (
        <SwipeRow
          testID="clip-row"
          icon="film-outline"
          title={item.Name}
          subtitle={joinIsolated([item.CameraName, when, item.ShareToken ? t('clips.shared') : null])}
          selected={split && item.Id === selectedId}
          accessory={ready ? <AppText variant="caption">{length}</AppText> : <ClipBadge status={item.Status} />}
          accessibilityValue={ready ? length : t('mobile.clipStatus.' + item.Status)}
          onPress={() => select(item.Id)}
          actions={[
            { name: 'rename', label: t('mobile.clip.rename'), icon: 'create-outline', onPress: () => setRenaming(item), testID: 'clip-row-rename' },
            { name: 'delete', label: t('common.delete'), icon: 'trash-outline', danger: true, onPress: () => remove(item), testID: 'clip-row-delete' },
          ]}
        />
      );
    },
    [i18n.language, split, selectedId, select, t, remove]
  );

  return (
    <>
      <SplitView
        testID="clips"
        backLabel={t('mobile.nav.clips')}
        onBack={clear}
        detail={
          selectedId ? (
            <ClipDetail
              key={selectedId}
              id={selectedId}
              onChanged={list.refresh}
              onDeleted={() => {
                clear();
                list.refresh();
              }}
            />
          ) : split ? (
            <EmptyState icon="film-outline" title={t('mobile.clips.choose')} />
          ) : null
        }
        master={
          <>
            <ErrorBanner error={action.error} onDismiss={action.clear} />
            <PagedList
              list={list}
              testID="clip-list"
              empty={{ icon: 'film-outline', title: t('mobile.clips.none'), message: t('mobile.clips.noneHelp'), actionLabel: t('mobile.camera.footage'), onAction: () => router.navigate('/footage') }}
              renderItem={renderItem}
            />
          </>
        }
      />
      {renaming ? <RenameClipSheet clip={renaming} onClose={() => setRenaming(null)} onRenamed={() => list.refresh()} /> : null}
      {dialog}
    </>
  );
}
