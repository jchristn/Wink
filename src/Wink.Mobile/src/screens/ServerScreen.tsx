import Constants from 'expo-constants';
import { useCallback } from 'react';
import { RefreshControl } from 'react-native';
import { useTranslation } from 'react-i18next';
import { useAuth, useClient } from '@/auth/AuthContext';
import { InsecureUrlWarning } from '@/components/app/NotEncrypted';
import { Banner, ErrorState, KeyValueRow, KpiCard, KpiGrid, LoadingState, Screen, Section, StatusBadge } from '@/components/ui';
import { describeError } from '@/data/errors';
import { useHome } from '@/data/HomeContext';
import { useQuery } from '@/data/useQuery';
import { formatBytes, formatDateTime } from '@/i18n/format';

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
