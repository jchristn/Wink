import { useCallback, useMemo, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { CameraEvent } from '@dashboard/shared/types';
import { EventRow } from '@/components/app/EventRow';
import { PagedList } from '@/components/app/PagedList';
import { EmptyState, SegmentedControl, SplitView } from '@/components/ui';
import { useHome } from '@/data/HomeContext';
import { useFocusRefresh } from '@/data/useFocusRefresh';
import { usePagedList } from '@/data/usePagedList';
import { useSelection } from '@/navigation/useSelection';
import { spacing } from '@/theme/typography';
import { EventDetail } from './EventDetail';

const routeFor = (id: string) => ({ pathname: '/event/[id]' as const, params: { id } });

/** Motion, and cameras that were found, went offline, or came back. Newest first. */
export function EventsScreen() {
  const { t } = useTranslation();
  const { nameOf } = useHome();
  const [filter, setFilter] = useState<'all' | 'unreviewed'>('all');
  const list = usePagedList<CameraEvent>('events', useMemo(() => (filter === 'unreviewed' ? { acknowledged: false } : {}), [filter]));
  const { selectedId, select, clear, split } = useSelection(routeFor);
  useFocusRefresh(list.refresh);

  return (
    <SplitView
      testID="events"
      backLabel={t('nav.events')}
      onBack={clear}
      detail={selectedId ? <EventDetail key={selectedId} id={selectedId} onChanged={list.refresh} /> : split ? <EmptyState icon="pulse-outline" title={t('mobile.events.choose')} /> : null}
      master={
        <PagedList
          list={list}
          testID="event-list"
          header={
            <View style={styles.filter}>
              <SegmentedControl
                label={t('mobile.events.show')}
                value={filter}
                onChange={setFilter}
                options={[
                  { value: 'all', label: t('mobile.events.all'), testID: 'events-all' },
                  { value: 'unreviewed', label: t('mobile.events.unreviewed'), testID: 'events-unreviewed' },
                ]}
              />
            </View>
          }
          empty={filter === 'all' ? { icon: 'pulse-outline', title: t('home.noEvents'), message: t('mobile.events.noneHelp') } : { icon: 'checkmark-done-outline', title: t('mobile.events.allReviewed') }}
          renderItem={useCallback(({ item }: { item: CameraEvent }) => <EventRow event={item} title={nameOf(item.CameraId)} selected={split && item.Id === selectedId} onPress={() => select(item.Id)} />, [nameOf, split, selectedId, select])}
        />
      }
    />
  );
}

const styles = StyleSheet.create({ filter: { padding: spacing.md, paddingBottom: 0 } });
