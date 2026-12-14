import { useCallback, useEffect, useMemo, useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { isMotionRangeId, type MotionRangeId } from '@dashboard/shared/motion';
import type { TimelineRangeId } from '@dashboard/shared/eventTimeline';
import type { CameraEvent } from '@dashboard/shared/types';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { EventRow } from '@/components/app/EventRow';
import { useEventActions } from '@/components/app/useEventActions';
import { PagedList } from '@/components/app/PagedList';
import { EventTimeline } from '@/components/motion/EventTimeline';
import { MotionHeatmap } from '@/components/motion/MotionHeatmap';
import { RecentMotion, type MotionFilter } from '@/components/motion/RecentMotion';
import { EmptyState, SegmentedControl, SplitView, SwipeActions, swipeAccessibility } from '@/components/ui';
import { useHome } from '@/data/HomeContext';
import { useFocusRefresh } from '@/data/useFocusRefresh';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { usePagedList } from '@/data/usePagedList';
import { useNotifications } from '@/notifications/NotificationsProvider';
import { useSelection } from '@/navigation/useSelection';
import { spacing } from '@/theme/typography';
import { EventDetail } from './EventDetail';

const routeFor = (id: string) => ({ pathname: '/event/[id]' as const, params: { id } });

/** The four views of the Events tab. */
export type EventsView = 'events' | 'timeline' | 'motion' | 'heatmap';
const VIEWS: EventsView[] = ['events', 'timeline', 'motion', 'heatmap'];

/** Every event; events per camera on a timeline; motion only, with pictures; or motion per camera over time. */
function ViewSwitch({ value, onChange }: { value: EventsView; onChange: (view: EventsView) => void }) {
  const { t } = useTranslation();
  return (
    <SegmentedControl
      label={t('mobile.events.views')}
      value={value}
      onChange={onChange}
      options={[
        { value: 'events', label: t('nav.events'), testID: 'events-view-events' },
        { value: 'timeline', label: t('nav.timeline'), testID: 'events-view-timeline' },
        { value: 'motion', label: t('mobile.nav.motion'), testID: 'events-view-motion' },
        { value: 'heatmap', label: t('timeline.views.heatmap'), testID: 'events-view-heatmap' },
      ]}
    />
  );
}

/**
 * Motion, and cameras that were found, went offline, or came back, newest first. The same tab shows a timeline of the
 * events of every camera, recent motion with pictures, and a heatmap of motion per camera, which leads to the motion of one camera at one time.
 */
export function EventsScreen() {
  const { t } = useTranslation();
  const params = useLocalSearchParams<{ view?: string; range?: string }>();
  const { nameOf } = useHome();
  const [view, setView] = useState<EventsView>(VIEWS.includes(params.view as EventsView) ? (params.view as EventsView) : 'events');
  const [range, setRange] = useState<MotionRangeId>(isMotionRangeId(params.range) ? params.range : 'day');
  const [timelineRange, setTimelineRange] = useState<TimelineRangeId>(isMotionRangeId(params.range) ? params.range : 'day');
  const [motion, setMotion] = useState<MotionFilter>({ cameraId: null, range, window: null });
  const [filter, setFilter] = useState<'all' | 'unreviewed'>('all');
  const list = usePagedList<CameraEvent>('events', useMemo(() => (filter === 'unreviewed' ? { acknowledged: false } : {}), [filter]));
  const { selectedId, select, clear, split } = useSelection(routeFor);
  useFocusRefresh(list.refresh);
  useAutoRefresh('events', () => void list.refresh(), view === 'events');
  const { refresh: refreshList } = list;
  // An alert that arrived while Wink is in front is about a new event.
  const { received } = useNotifications();
  useEffect(() => {
    if (received) void refreshList();
  }, [received, refreshList]);
  const changed = useCallback(
    (_event: CameraEvent | null, id: string) => {
      if (!_event && id === selectedId) clear();
      refreshList();
    },
    [selectedId, clear, refreshList]
  );
  const actions = useEventActions(select, changed);
  const { swipe } = actions;

  const switcher = <ViewSwitch value={view} onChange={(next) => { clear(); setView(next); }} />;
  const renderEvent = useCallback(
    ({ item }: { item: CameraEvent }) => {
      const buttons = swipe(item);
      return (
        <SwipeActions actions={buttons}>
          <EventRow event={item} title={nameOf(item.CameraId)} selected={split && item.Id === selectedId} onPress={() => select(item.Id)} {...swipeAccessibility(buttons)} />
        </SwipeActions>
      );
    },
    [nameOf, split, selectedId, select, swipe]
  );

  const extras = (
    <>
      <ErrorBanner error={actions.error} onDismiss={actions.clearError} />
      {actions.dialog}
    </>
  );

  if (view === 'heatmap') {
    return (
      <View style={styles.fill} testID="events">
        <MotionHeatmap
          range={range}
          onRange={setRange}
          header={switcher}
          onCell={(cameraId, window) => {
            setMotion({ cameraId, range, window });
            setView('motion');
          }}
        />
      </View>
    );
  }

  const master =
    view === 'timeline' ? (
      <EventTimeline range={timelineRange} onRange={setTimelineRange} onOpen={select} onChanged={changed} header={switcher} />
    ) : view === 'motion' ? (
      <RecentMotion
        filter={motion}
        onFilter={(next) => {
          setMotion(next);
          setRange(next.range);
        }}
        onOpen={select}
        header={switcher}
      />
    ) : (
      <PagedList
        list={list}
        testID="event-list"
        header={
          <View style={styles.filter}>
            {switcher}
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
        renderItem={renderEvent}
      />
    );

  return (
    <>
    {extras}
    <SplitView
      testID="events"
      backLabel={t('nav.events')}
      onBack={clear}
      detail={selectedId ? <EventDetail key={selectedId} id={selectedId} onChanged={list.refresh} /> : split ? <EmptyState icon="pulse-outline" title={t('mobile.events.choose')} /> : null}
      master={master}
    />
    </>
  );
}

const styles = StyleSheet.create({ fill: { flex: 1 }, filter: { padding: spacing.md, paddingBottom: 0 } });
