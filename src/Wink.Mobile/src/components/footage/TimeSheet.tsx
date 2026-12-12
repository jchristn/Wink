import DateTimePicker, { DateTimePickerAndroid } from '@react-native-community/datetimepicker';
import { useState } from 'react';
import { Platform, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { BottomSheet, Button, FormActions } from '@/components/ui';
import { useTheme } from '@/theme/ThemeContext';

/** The chosen clock time on the day of `time`. */
function onSameDay(time: number, picked: Date): number {
  const d = new Date(time);
  d.setHours(picked.getHours(), picked.getMinutes(), 0, 0);
  return d.getTime();
}

/** Android shows its own clock dialog. Call this from a button; iOS uses TimeSheet. */
export function openAndroidClock(time: number, onPick: (time: number) => void): void {
  DateTimePickerAndroid.open({ value: new Date(time), mode: 'time', onChange: (event, picked) => event.type === 'set' && picked && onPick(onSameDay(time, picked)) });
}

/** Choose a clock time to go to. */
export function TimeSheet({ open, time, onClose, onPick }: { open: boolean; time: number; onClose: () => void; onPick: (time: number) => void }) {
  return open && Platform.OS === 'ios' ? <Wheels time={time} onClose={onClose} onPick={onPick} /> : null;
}

function Wheels({ time, onClose, onPick }: { time: number; onClose: () => void; onPick: (time: number) => void }) {
  const { t, i18n } = useTranslation();
  const { dark, colors } = useTheme();
  const [value, setValue] = useState(() => new Date(time));
  return (
    <BottomSheet
      open
      title={t('mobile.footage.jump')}
      onClose={onClose}
      closeLabel={t('common.close')}
      footer={
        <FormActions>
          <Button label={t('common.cancel')} variant="ghost" onPress={onClose} />
          <Button
            testID="jump-go"
            label={t('mobile.footage.go')}
            onPress={() => {
              onClose();
              onPick(onSameDay(time, value));
            }}
          />
        </FormActions>
      }
    >
      <View style={{ alignItems: 'center' }}>
        <DateTimePicker testID="jump-time" mode="time" display="spinner" value={value} locale={i18n.language} themeVariant={dark ? 'dark' : 'light'} textColor={colors.text} onChange={(_event, picked) => picked && setValue(picked)} />
      </View>
    </BottomSheet>
  );
}
