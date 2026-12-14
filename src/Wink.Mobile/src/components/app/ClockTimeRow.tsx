import DateTimePicker, { DateTimePickerAndroid } from '@react-native-community/datetimepicker';
import { useRef, useState } from 'react';
import { Platform, StyleSheet, View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { BottomSheet, Button, FormActions, ListRow } from '@/components/ui';
import { formatTime } from '@/i18n/format';
import { useTheme } from '@/theme/ThemeContext';

const asDate = (minute: number) => new Date(2000, 0, 1, Math.floor(minute / 60), minute % 60);
const asMinute = (date: Date) => date.getHours() * 60 + date.getMinutes();

/** A time of day, such as 22:00, in the app language. */
export function formatMinute(minute: number, locale: string): string {
  return formatTime(asDate(minute), locale, false);
}

/** A row that shows a time of day and opens a clock to change it: Android's own dialog, or wheels in a sheet on iOS. */
export function ClockTimeRow({ label, minute, onChange, testID }: { label: string; minute: number; onChange: (minute: number) => void; testID: string }) {
  const { t, i18n } = useTranslation();
  const { dark, colors } = useTheme();
  const [open, setOpen] = useState(false);
  const [value, setValue] = useState(() => asDate(minute));
  const row = useRef<View | null>(null);
  const start = () => {
    if (Platform.OS === 'android') {
      DateTimePickerAndroid.open({ value: asDate(minute), mode: 'time', onChange: (event, picked) => event.type === 'set' && picked && onChange(asMinute(picked)) });
      return;
    }
    setValue(asDate(minute));
    setOpen(true);
  };
  return (
    <>
      <View ref={row}>
        <ListRow testID={testID} icon="time-outline" title={label} subtitle={formatMinute(minute, i18n.language)} accessibilityHint={t('mobile.alerts.pickTime')} onPress={start} />
      </View>
      <BottomSheet
        open={open}
        title={label}
        onClose={() => setOpen(false)}
        closeLabel={t('common.close')}
        returnFocusRef={row}
        footer={
          <FormActions>
            <Button label={t('common.cancel')} variant="ghost" onPress={() => setOpen(false)} />
            <Button
              testID={testID + '-set'}
              label={t('common.save')}
              onPress={() => {
                setOpen(false);
                onChange(asMinute(value));
              }}
            />
          </FormActions>
        }
      >
        <View style={styles.center}>
          <DateTimePicker testID={testID + '-picker'} mode="time" display="spinner" value={value} locale={i18n.language} themeVariant={dark ? 'dark' : 'light'} textColor={colors.text} onChange={(_event, picked) => picked && setValue(picked)} />
        </View>
      </BottomSheet>
    </>
  );
}

const styles = StyleSheet.create({ center: { alignItems: 'center' } });
