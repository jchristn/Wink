import { useState } from 'react';
import { StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { addDays, dayKey } from '@dashboard/shared/localDay';
import { BottomSheet, Button, Icon, IconButton, ListRow } from '@/components/ui';
import { formatDay } from '@/i18n/format';
import { spacing } from '@/theme/typography';

const MAX_DAYS = 400;

/** Days from today back to the oldest video. */
export function daysBack(oldest: string | null, today: string): string[] {
  const days = [today];
  const first = oldest ? dayKey(oldest) : today;
  while (days[days.length - 1] > first && days.length < MAX_DAYS) days.push(addDays(days[days.length - 1], -1));
  return days;
}

/** The day being watched, with a step back, a step forward, and a list. */
export function DayPicker({ day, oldest, onChange }: { day: string; oldest: string | null; onChange: (day: string) => void }) {
  const { t, i18n } = useTranslation();
  const [open, setOpen] = useState(false);
  const today = dayKey(new Date());
  const days = daysBack(oldest, today);
  const label = formatDay(day, t, i18n.language);
  return (
    <View style={styles.row}>
      <IconButton testID="day-previous" icon="chevron-back" label={t('mobile.day.previous')} onPress={() => onChange(addDays(day, -1))} disabled={day <= days[days.length - 1]} />
      <Button testID="day" label={label} icon="calendar-outline" variant="ghost" onPress={() => setOpen(true)} style={styles.day} />
      <IconButton testID="day-next" icon="chevron-forward" label={t('mobile.day.next')} onPress={() => onChange(addDays(day, 1))} disabled={day >= today} />
      <BottomSheet open={open} title={t('mobile.day.choose')} onClose={() => setOpen(false)} closeLabel={t('common.close')}>
        {days.map((key) => (
          <ListRow
            key={key}
            testID={'day-' + key}
            title={formatDay(key, t, i18n.language)}
            selected={key === day}
            accessory={key === day ? <Icon name="checkmark" color="primary" /> : null}
            onPress={() => {
              setOpen(false);
              onChange(key);
            }}
          />
        ))}
      </BottomSheet>
    </View>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', paddingHorizontal: spacing.xs },
  day: { flex: 1, marginBottom: 0 },
});
