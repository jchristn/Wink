import type { ReactElement } from 'react';
import { ActivityIndicator, FlatList, RefreshControl, StyleSheet, View, type ListRenderItem } from 'react-native';
import { useTranslation } from 'react-i18next';
import { EmptyState, ErrorState, LoadingState, type IconName } from '@/components/ui';
import { describeError } from '@/data/errors';
import type { PagedList as State } from '@/data/usePagedList';
import { useTheme } from '@/theme/ThemeContext';
import { spacing } from '@/theme/typography';

interface Props<T extends { Id: string }> {
  list: State<T>;
  renderItem: ListRenderItem<T>;
  header?: ReactElement;
  empty: { icon: IconName; title: string; message?: string; actionLabel?: string; onAction?: () => void };
  testID?: string;
}

/** A list that loads more as it scrolls, with pull to refresh and the loading, empty, and error states. */
export function PagedList<T extends { Id: string }>({ list, renderItem, header, empty, testID }: Props<T>) {
  const { t } = useTranslation();
  const { colors } = useTheme();
  const { items, error, loading, reload, loadMore } = list;
  return (
    <FlatList
      testID={testID}
      data={items}
      keyExtractor={(x) => x.Id}
      renderItem={renderItem}
      style={{ backgroundColor: colors.background }}
      contentContainerStyle={styles.content}
      onEndReachedThreshold={0.5}
      onEndReached={loadMore}
      refreshControl={<RefreshControl refreshing={loading && items.length > 0} onRefresh={reload} tintColor={colors.primary} />}
      ListHeaderComponent={header}
      ListEmptyComponent={error ? <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={reload} /> : loading ? <LoadingState label={t('common.loading')} /> : <EmptyState {...empty} />}
      ListFooterComponent={
        items.length && loading ? (
          <View style={styles.footer}>
            <ActivityIndicator color={colors.primary} />
          </View>
        ) : null
      }
    />
  );
}

const styles = StyleSheet.create({ content: { flexGrow: 1, paddingBottom: spacing.xl }, footer: { padding: spacing.lg } });
