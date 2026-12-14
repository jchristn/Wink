import { router } from 'expo-router';
import { useCallback, useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import type { Clip } from '@dashboard/shared/types';
import { ClipBadge } from '@/components/app/badges';
import { PagedList } from '@/components/app/PagedList';
import { AppText, EmptyState, ListRow, SplitView } from '@/components/ui';
import { useFocusRefresh } from '@/data/useFocusRefresh';
import { usePagedList } from '@/data/usePagedList';
import { usePolling } from '@/data/usePolling';
import { formatDateTime, formatLength, joinIsolated } from '@/i18n/format';
import { useSelection } from '@/navigation/useSelection';
import { ClipDetail } from './ClipDetail';

const routeFor = (id: string) => ({ pathname: '/clip/[id]' as const, params: { id } });
const PROCESSING_MS = 3000;

/** Parts of recordings that people saved. */
export function ClipsScreen() {
  const { t, i18n } = useTranslation();
  const list = usePagedList<Clip>('clips', useMemo(() => ({}), []));
  const { selectedId, select, clear, split } = useSelection(routeFor);
  useFocusRefresh(list.refresh);
  usePolling(list.refresh, list.items.some((c) => c.Status === 'Processing') ? PROCESSING_MS : null);

  const renderItem = useCallback(
    ({ item }: { item: Clip }) => {
      const when = formatDateTime(item.StartUtc, i18n.language);
      const length = formatLength(item.DurationMs);
      const ready = item.Status === 'Ready';
      return (
        <ListRow
          testID="clip-row"
          icon="film-outline"
          title={item.Name}
          subtitle={joinIsolated([item.CameraName, when, item.ShareToken ? t('clips.shared') : null])}
          selected={split && item.Id === selectedId}
          accessory={ready ? <AppText variant="caption">{length}</AppText> : <ClipBadge status={item.Status} />}
          accessibilityValue={ready ? length : t('mobile.clipStatus.' + item.Status)}
          onPress={() => select(item.Id)}
        />
      );
    },
    [i18n.language, split, selectedId, select, t]
  );

  return (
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
        <PagedList
          list={list}
          testID="clip-list"
          empty={{ icon: 'film-outline', title: t('mobile.clips.none'), message: t('mobile.clips.noneHelp'), actionLabel: t('mobile.camera.footage'), onAction: () => router.navigate('/footage') }}
          renderItem={renderItem}
        />
      }
    />
  );
}
