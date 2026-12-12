import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { isNetwork, suggestNetwork } from '@dashboard/shared/network';
import type { DiscoveryStatus } from '@dashboard/shared/types';
import { useAuth, useClient } from '@/auth/AuthContext';
import { AppText, BottomSheet, Button, FormActions, TextField } from '@/components/ui';
import { useAction } from '@/data/useAction';
import { spacing } from '@/theme/typography';
import { ErrorBanner } from './ErrorBanner';

/** Asks which network the cameras are on, for a server that cannot tell. */
export function NetworkSheet({ open, onClose, onSaved }: { open: boolean; onClose: () => void; onSaved: (status: DiscoveryStatus) => void }) {
  const { t } = useTranslation();
  const client = useClient();
  const { serverUrl } = useAuth();
  const { busy, error, run, clear } = useAction();
  const [network, setNetwork] = useState(() => suggestNetwork(/^https?:\/\/([^/:]+)/i.exec(serverUrl)?.[1]) ?? '');
  const save = async () => {
    if (await run(async () => onSaved(await client.setDiscoveryNetworks([network.trim()])))) onClose();
  };
  return (
    <BottomSheet
      open={open}
      title={t('mobile.network.title')}
      onClose={onClose}
      closeLabel={t('common.close')}
      footer={
        <FormActions>
          <Button label={t('common.cancel')} variant="ghost" onPress={onClose} />
          <Button testID="network-save" label={t('mobile.network.search')} onPress={() => void save()} busy={busy} disabled={!isNetwork(network)} />
        </FormActions>
      }
    >
      <ErrorBanner error={error} onDismiss={clear} />
      <AppText muted style={{ marginBottom: spacing.lg }}>
        {t('mobile.network.help')}
      </AppText>
      <TextField testID="network" label={t('mobile.network.label')} value={network} onChangeText={setNetwork} placeholder="192.168.1.0/24" autoCapitalize="none" autoCorrect={false} keyboardType="numbers-and-punctuation" />
    </BottomSheet>
  );
}
