import type { ReactNode } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, Text, TextInput, View, type TextInputProps, type TextProps } from 'react-native';
import { useTranslation } from 'react-i18next';
import { describeError } from '@/data/errors';
import { useColors, type Colors } from '@/theme';

/** Text in the theme's colors. */
export function Label({ tone = 'text', bold = false, size = 16, style, ...rest }: TextProps & { tone?: keyof Colors; bold?: boolean; size?: number }) {
  const c = useColors();
  return <Text {...rest} style={[{ color: c[tone], fontSize: size, fontWeight: bold ? '600' : '400' }, style]} />;
}

export function Button({ title, onPress, disabled = false, kind = 'primary', testID }: { title: string; testID?: string; onPress: () => void; disabled?: boolean; kind?: 'primary' | 'plain' | 'danger' }) {
  const c = useColors();
  const solid = kind === 'primary';
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ disabled }}
      testID={testID}
      disabled={disabled}
      onPress={onPress}
      style={({ pressed }) => [styles.button, { backgroundColor: solid ? c.primary : 'transparent', borderColor: solid ? c.primary : c.border, opacity: disabled ? 0.5 : pressed ? 0.8 : 1 }]}
    >
      <Label bold tone={solid ? 'onPrimary' : kind === 'danger' ? 'danger' : 'primary'}>
        {title}
      </Label>
    </Pressable>
  );
}

export function Field({ label, ...rest }: TextInputProps & { label: string }) {
  const c = useColors();
  return (
    <View style={styles.field}>
      <Label size={14} bold>
        {label}
      </Label>
      <TextInput accessibilityLabel={label} placeholderTextColor={c.muted} {...rest} style={[styles.input, { color: c.text, borderColor: c.border, backgroundColor: c.surface }]} />
    </View>
  );
}

/** A choice in a row of choices. */
export function Chip({ title, selected, onPress }: { title: string; selected: boolean; onPress: () => void }) {
  const c = useColors();
  return (
    <Pressable accessibilityRole="button" accessibilityState={{ selected }} onPress={onPress} style={[styles.chip, { backgroundColor: selected ? c.primary : c.surface, borderColor: selected ? c.primary : c.border }]}>
      <Label size={14} tone={selected ? 'onPrimary' : 'text'}>
        {title}
      </Label>
    </Pressable>
  );
}

/** Status text with a colored dot, so color is never the only sign. */
export function Status({ tone, label }: { tone: 'success' | 'danger' | 'warning' | 'muted'; label: string }) {
  const c = useColors();
  return (
    <View style={styles.status}>
      <View style={[styles.dot, { backgroundColor: c[tone] }]} />
      <Label size={14} tone="muted">
        {label}
      </Label>
    </View>
  );
}

/** What a list shows when it has no rows: a spinner, an error with a retry, or a message. */
export function ListState({ loading, error, empty, onRetry, children }: { loading: boolean; error: unknown; empty: string; onRetry: () => void; children?: ReactNode }) {
  const { t } = useTranslation();
  const c = useColors();
  if (error) {
    return (
      <View style={styles.state}>
        <Label tone="danger" style={styles.center} accessibilityRole="alert">
          {describeError(t, error)}
        </Label>
        <Button kind="plain" title={t('common.retry')} onPress={onRetry} />
      </View>
    );
  }
  if (loading) {
    return (
      <View style={styles.state}>
        <ActivityIndicator color={c.primary} accessibilityLabel={t('common.loading')} />
      </View>
    );
  }
  return (
    <View style={styles.state}>
      <Label tone="muted" style={styles.center}>
        {empty}
      </Label>
      {children}
    </View>
  );
}

const styles = StyleSheet.create({
  button: { minHeight: 48, paddingHorizontal: 16, borderWidth: 1, borderRadius: 8, alignItems: 'center', justifyContent: 'center' },
  field: { gap: 6 },
  input: { minHeight: 48, paddingHorizontal: 12, borderWidth: 1, borderRadius: 8, fontSize: 16 },
  chip: { minHeight: 44, paddingHorizontal: 14, borderWidth: 1, borderRadius: 22, justifyContent: 'center' },
  status: { flexDirection: 'row', alignItems: 'center', gap: 6 },
  dot: { width: 8, height: 8, borderRadius: 4 },
  state: { padding: 32, gap: 16, alignItems: 'center' },
  center: { textAlign: 'center' },
});
