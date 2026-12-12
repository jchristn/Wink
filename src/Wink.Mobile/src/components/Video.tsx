import { useCallback, useEffect } from 'react';
import { useEvent } from 'expo';
import { useVideoPlayer, VideoView } from 'expo-video';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { MediaLink } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { useQuery } from '@/data/useQuery';
import { ListState } from './ui';

const RETRY_MS = 5000;

function Player({ url, live, label, onFail }: { url: string; live: boolean; label: string; onFail: () => void }) {
  const { t } = useTranslation();
  const player = useVideoPlayer({ uri: url, contentType: live ? 'hls' : 'progressive' }, (p) => {
    p.muted = true;
    p.play();
  });
  const { status } = useEvent(player, 'statusChange', { status: player.status });
  useEffect(() => {
    if (!live || status !== 'error') return undefined;
    const timer = setTimeout(onFail, RETRY_MS);
    return () => clearTimeout(timer);
  }, [live, status, onFail]);

  return (
    <View style={styles.fill}>
      <VideoView player={player} style={styles.fill} contentFit="contain" nativeControls accessibilityLabel={label} />
      {status === 'error' ? (
        <View style={styles.over}>
          <ListState loading={false} error={null} empty={live ? t('live.lost') : t('recordings.playFailed')} onRetry={onFail} />
        </View>
      ) : null}
    </View>
  );
}

/** Plays a temporary media link. A live stream that fails, or whose link expires, gets a new link after a moment. */
export function Video({ link, live = false, label }: { link: () => Promise<MediaLink>; live?: boolean; label: string }) {
  const client = useClient();
  const { data, error, loading, reload } = useQuery(link);
  const again = useCallback(() => void reload(), [reload]);
  return (
    <View style={styles.frame}>
      {data && !error ? <Player key={data.Url} url={client.mediaUrl(data)} live={live} label={label} onFail={again} /> : <ListState loading={loading} error={error} empty="" onRetry={again} />}
    </View>
  );
}

const styles = StyleSheet.create({
  frame: { width: '100%', aspectRatio: 16 / 9, backgroundColor: '#0b0d10', justifyContent: 'center' },
  fill: { flex: 1 },
  over: { position: 'absolute', top: 0, left: 0, right: 0, bottom: 0, justifyContent: 'center', backgroundColor: 'rgba(11,13,16,0.6)' },
});
