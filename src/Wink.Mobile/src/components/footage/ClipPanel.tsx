import { useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { videoWithin } from '@dashboard/shared/playback';
import type { Clip, TimeRange } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { ErrorBanner } from '@/components/app/ErrorBanner';
import { AppText, Button, FormActions, Section, TextField } from '@/components/ui';
import { useAction } from '@/data/useAction';
import { formatLength, formatTime } from '@/i18n/format';
import { spacing } from '@/theme/typography';

export interface Range {
  start: number;
  end: number;
}

/** Longest clip. The server has its own limit and refuses a longer one. */
export const MAX_CLIP_MS = 60 * 60000;

/** Why a range cannot be saved, as a translation key. Null when it can. */
export function clipProblem(range: Range, spans: TimeRange[]): string | null {
  if (range.end - range.start < 1000) return 'mobile.clip.tooShort';
  if (range.end - range.start > MAX_CLIP_MS) return 'mobile.clip.tooLong';
  return videoWithin(spans, range.start, range.end) > 0 ? null : 'mobile.clip.noVideo';
}

/** One end of the clip: its time, and a button that moves it to the moment being watched. */
function End({ label, time, action, testID, onSet }: { label: string; time: number; action: string; testID: string; onSet: () => void }) {
  const { i18n } = useTranslation();
  return (
    <View style={styles.end}>
      <AppText variant="caption" muted>
        {label}
      </AppText>
      <AppText variant="heading" testID={testID + '-time'}>
        {formatTime(time, i18n.language)}
      </AppText>
      <Button label={action} variant="secondary" onPress={onSet} testID={testID} />
    </View>
  );
}

/** Choose the start and end of a clip on the timeline, name it, and save it. */
export function ClipPanel({ cameraId, time, range, spans, onChange, onClose, onSaved, onShare }: { cameraId: string; time: number; range: Range; spans: TimeRange[]; onChange: (range: Range) => void; onClose: () => void; onSaved: () => void; onShare: (clip: Clip) => void }) {
  const { t } = useTranslation();
  const client = useClient();
  const { busy, error, run, clear } = useAction();
  const [name, setName] = useState('');
  const problem = clipProblem(range, spans);
  const [task, setTask] = useState<'save' | 'share' | null>(null);
  // Sharing saves the clip first. Its link works at once, and its page shows the video when the clip is ready.
  const save = async (share: boolean) => {
    const details = { CameraId: cameraId, StartUtc: new Date(range.start).toISOString(), EndUtc: new Date(range.end).toISOString(), Name: name.trim() || undefined };
    let made: Clip | null = null;
    setTask(share ? 'share' : 'save');
    const done = await run(async () => void (made = await client.createClip(details)));
    setTask(null);
    if (!done || !made) return;
    if (share) onShare(made);
    else onSaved();
  };
  return (
    <View testID="clip-panel" style={styles.wrap}>
      <ErrorBanner error={error} onDismiss={clear} />
      <Section title={t('mobile.clip.title')} footer={t('mobile.clip.help')}>
        <View style={styles.body}>
          <View style={styles.ends}>
            {/* Moving one end past the other keeps the clip the same length. */}
            <End testID="clip-start" label={t('mobile.clip.start')} action={t('mobile.clip.setStart')} time={range.start} onSet={() => onChange({ start: time, end: time < range.end ? range.end : time + (range.end - range.start) })} />
            <End testID="clip-end" label={t('mobile.clip.end')} action={t('mobile.clip.setEnd')} time={range.end} onSet={() => onChange({ start: time > range.start ? range.start : time - (range.end - range.start), end: time })} />
          </View>
          <AppText testID="clip-length" variant="label" color={problem ? 'danger' : 'text'} accessibilityRole={problem ? 'alert' : undefined} style={styles.length}>
            {problem ? t(problem) : t('mobile.clip.length', { length: formatLength(range.end - range.start) })}
          </AppText>
          <TextField testID="clip-name" label={t('mobile.clip.name')} value={name} onChangeText={setName} placeholder={t('mobile.clip.namePlaceholder')} maxLength={128} editable={!busy} />
          <FormActions>
            <Button testID="clip-cancel" label={t('common.cancel')} variant="ghost" onPress={onClose} />
            <Button testID="clip-share-link" label={t('footage.shareLink')} icon="link-outline" variant="secondary" onPress={() => void save(true)} busy={busy && task === 'share'} disabled={!!problem || busy} />
            <Button testID="clip-save" label={t('mobile.clip.save')} icon="cut-outline" onPress={() => void save(false)} busy={busy && task === 'save'} disabled={!!problem || busy} />
          </FormActions>
        </View>
      </Section>
    </View>
  );
}

const styles = StyleSheet.create({
  wrap: { marginTop: spacing.xs },
  body: { padding: spacing.lg, paddingBottom: spacing.sm },
  ends: { flexDirection: 'row', flexWrap: 'wrap', gap: spacing.lg },
  end: { flexGrow: 1, flexBasis: 130, gap: spacing.xs },
  length: { marginVertical: spacing.md },
});
