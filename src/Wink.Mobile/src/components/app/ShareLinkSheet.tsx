import { useEffect, useState } from 'react';
import { Linking, Share, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { Clip } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { AppText, Banner, BottomSheet, Button, LoadingState } from '@/components/ui';
import { useAction } from '@/data/useAction';
import { formatDateTime } from '@/i18n/format';
import { spacing } from '@/theme/typography';
import { ErrorBanner } from './ErrorBanner';

/**
 * The public link of a clip. Opening it shares a clip that is not shared yet. Anyone with the link can watch and download the
 * clip without signing in, until it is no longer shared or the clip is deleted.
 */
export function ShareLinkSheet({ clip, onClose, onChange }: { clip: Clip; onClose: () => void; onChange?: (clip: Clip) => void }) {
  const { t, i18n } = useTranslation();
  const client = useClient();
  const { busy, error, run, clear } = useAction();
  const [current, setCurrent] = useState(clip);

  useEffect(() => {
    if (clip.ShareToken) return;
    void run(async () => {
      const shared = await client.shareClip(clip.Id);
      setCurrent(shared);
      onChange?.(shared);
    });
    // Only once, when the sheet opens.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const url = current.ShareToken ? client.sharePageUrl(current.ShareToken) : null;
  const stop = async () => {
    const done = await run(async () => {
      const unshared = await client.unshareClip(current.Id);
      onChange?.(unshared);
    });
    if (done) onClose();
  };

  return (
    <BottomSheet
      open
      testID="share-sheet"
      title={t('share.title')}
      onClose={onClose}
      closeLabel={t('common.close')}
      footer={
        <View style={styles.actions}>
          <Button testID="share-send" label={t('mobile.share.send')} icon="share-outline" onPress={() => url && void Share.share({ message: url, url })} disabled={!url} />
          <Button testID="share-open" label={t('share.open')} icon="open-outline" variant="secondary" onPress={() => url && void Linking.openURL(url)} disabled={!url} />
          <Button testID="share-stop" label={t('share.stop')} icon="close-circle-outline" variant="ghost" onPress={() => void stop()} disabled={!url || busy} />
        </View>
      }
    >
      <ErrorBanner error={error} onDismiss={clear} />
      {!url && busy ? <LoadingState label={t('share.making')} /> : null}
      {url ? (
        <View style={styles.body}>
          <AppText variant="caption" muted>
            {t('share.link')}
          </AppText>
          <AppText testID="share-url" variant="mono" selectable>
            {url}
          </AppText>
          <AppText muted>
            {t('share.help')} {current.ExpiresUtc ? t('share.expires', { time: formatDateTime(current.ExpiresUtc, i18n.language) }) : ''}
          </AppText>
          {current.Status === 'Processing' ? <AppText muted>{t('share.processing')}</AppText> : null}
          <Banner tone="info" title={t('share.outside')} />
        </View>
      ) : null}
    </BottomSheet>
  );
}

const styles = StyleSheet.create({
  body: { gap: spacing.md },
  actions: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm, justifyContent: 'flex-end' },
});
