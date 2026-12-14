import Constants from 'expo-constants';
import { useCallback } from 'react';
import { RefreshControl, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { Overview } from '@dashboard/shared/types';
import { useAuth, useClient } from '@/auth/AuthContext';
import { InsecureUrlWarning } from '@/components/app/NotEncrypted';
import { AppText, Banner, ErrorState, KeyValueRow, KpiCard, KpiGrid, LoadingState, Screen, Section, StatusBadge } from '@/components/ui';
import { useAutoRefresh } from '@/data/AutoRefreshContext';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { useQuery } from '@/data/useQuery';
import { formatBytes, formatDateTime } from '@/i18n/format';
import { spacing } from '@/theme/typography';

/** Hours rounded to whole days from two days up, and to whole hours below, so that `kept` reads well. */
export function roughHours(hours: number): number {
  return hours >= 48 ? Math.round(hours / 24) * 24 : Math.max(1, Math.round(hours));
}

/** How fast video arrives, the space that the days kept need at that rate, and whether it fits. */
function SpaceNeeded({ overview, kept }: { overview: Overview; kept: (hours: number) => string }) {
  const { t, i18n } = useTranslation();
  const rate = overview.RecordingBytesPerHour ?? null;
  const hours = overview.RecordingRetentionHours ?? null;
  const needed = overview.RecordingBytesNeeded ?? null;
  const available = overview.RecordingBytesAvailable ?? null;
  // The server counts that some cameras delete video without motion sooner, which a plain division by the rate does not.
  const lasts = overview.RecordingHoursAvailable ?? null;
  const size = (bytes: number) => formatBytes(bytes, i18n.language);
  if (rate === null || needed === null || hours === null) {
    return (
      <View testID="space-needed">
        <Section title={t('home.storage.estimateTitle')}>
          <AppText muted style={styles.note}>
            {t('home.storage.noRate')}
          </AppText>
        </Section>
      </View>
    );
  }
  const fits = available === null || available >= needed;
  return (
    <View testID="space-needed">
      <Section title={t('home.storage.estimateTitle')} footer={t('home.storage.perDay', { size: size(rate * 24) })}>
        <KeyValueRow label={t('home.storage.arriving')} value={t('home.storage.perHour', { size: size(rate) })} />
        <KeyValueRow label={t('home.storage.needed', { time: kept(hours) })} value={size(needed)} />
        {available !== null ? <KeyValueRow label={t('mobile.server.available')} value={size(available)} /> : null}
        {available !== null ? (
          <View style={styles.note}>
            <AppText testID={fits ? 'space-fits' : 'space-short'} color={fits ? 'text' : 'danger'} accessibilityRole={fits ? undefined : 'alert'}>
              {fits ? t('home.storage.fits', { size: size(available - needed) }) : t('home.storage.short', { time: kept(roughHours(lasts ?? (rate > 0 ? available / rate : 0))) })}
            </AppText>
          </View>
        ) : null}
      </Section>
    </View>
  );
}

/** The server: how full it is, how long it keeps video, and its version. Changing settings is for the dashboard. */
export function ServerScreen() {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { serverUrl } = useAuth();
  const { overview, refresh } = useHome();
  const { data, error, loading, reload } = useQuery(
    useCallback(async () => {
      const [info, health] = await Promise.all([client.getServerInfo(), client.getHealth()]);
      return { info, health };
    }, [client])
  );
  const size = (bytes: number | null | undefined) => (bytes === null || bytes === undefined ? t('common.unknown') : formatBytes(bytes, i18n.language));
  // Whole days from two on. One day is 24 hours, which needs no singular: Hermes has no plural rules.
  const kept = (hours: number) => (hours >= 48 && hours % 24 === 0 ? t('mobile.server.days', { n: hours / 24 }) : t('mobile.server.hours', { n: hours }));
  const refreshAll = () => {
    void reload();
    void refresh();
  };
  useAutoRefresh('server', refreshAll);
  if (!data) return <Screen>{error && !loading ? <ErrorState title={describeError(t, error)} retryLabel={t('common.retry')} onRetry={() => void reload()} /> : <LoadingState label={t('common.loading')} />}</Screen>;

  const { info, health } = data;
  return (
    <Screen testID="server" refreshControl={<RefreshControl refreshing={loading} onRefresh={refreshAll} />}>
      <InsecureUrlWarning url={serverUrl} />
      {health.FfmpegAvailable ? null : <Banner tone="danger" title={t('mobile.server.noFfmpeg')} />}
      {overview ? (
        <KpiGrid>
          <KpiCard label={t('mobile.server.cameras')} value={t('mobile.live.online', { online: overview.CamerasOnline, total: overview.CamerasTotal })} />
          <KpiCard label={t('mobile.server.free')} value={size(overview.FreeBytes)} />
          <KpiCard label={t('mobile.server.recorded')} value={size(overview.RecordingBytes)} />
          <KpiCard label={t('mobile.nav.clips')} value={size(overview.ClipBytes)} />
        </KpiGrid>
      ) : null}
      {overview ? <SpaceNeeded overview={overview} kept={kept} /> : null}
      <Section title={t('mobile.server.keeping')} footer={t('mobile.server.keepingHelp')}>
        <KeyValueRow testID="retention" label={t('mobile.server.recordings')} value={kept(info.RecordingRetentionHours)} />
        <KeyValueRow label={t('mobile.nav.clips')} value={info.ClipRetentionDays ? kept(info.ClipRetentionDays * 24) : t('mobile.server.forGood')} />
        <KeyValueRow label={t('mobile.server.storage')} value={info.StorageDirectory} mono />
      </Section>
      <Section title={t('mobile.server.title')}>
        <KeyValueRow label={t('server.status')}>
          <StatusBadge tone={health.Status === 'Healthy' ? 'success' : 'warning'} label={t('enums.health.' + health.Status, { defaultValue: health.Status })} />
        </KeyValueRow>
        <KeyValueRow label={t('cameras.address')} value={serverUrl} />
        <KeyValueRow label={t('server.version')} value={info.Version} />
        <KeyValueRow label={t('server.started')} value={formatDateTime(info.StartedUtc, i18n.language)} />
        <KeyValueRow label={t('mobile.server.appVersion')} value={Constants.expoConfig?.version} />
      </Section>
    </Screen>
  );
}

const styles = StyleSheet.create({
  note: { padding: spacing.lg },
});
