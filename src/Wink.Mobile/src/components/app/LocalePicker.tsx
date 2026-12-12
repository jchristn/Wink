import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { BottomSheet, Icon, ListRow } from '@/components/ui';
import { changeLocale, LOCALE_NAMES, pickLocale, type LocaleCode } from '@/i18n';

/** The language row and its sheet. */
export function LocalePicker() {
  const { t, i18n } = useTranslation();
  const [open, setOpen] = useState(false);
  const [restart, setRestart] = useState(false);
  const current = pickLocale(i18n.language);
  return (
    <>
      <ListRow testID="language" icon="language-outline" title={t('common.language')} subtitle={restart ? t('mobile.prefs.restart') : LOCALE_NAMES[current]} onPress={() => setOpen(true)} />
      <BottomSheet open={open} title={t('common.language')} onClose={() => setOpen(false)} closeLabel={t('common.close')}>
        {(Object.entries(LOCALE_NAMES) as [LocaleCode, string][]).map(([code, name]) => (
          <ListRow
            key={code}
            testID={'language-' + code}
            title={name}
            selected={code === current}
            accessory={code === current ? <Icon name="checkmark" color="primary" /> : null}
            onPress={() => {
              setOpen(false);
              void changeLocale(code).then(setRestart);
            }}
          />
        ))}
      </BottomSheet>
    </>
  );
}
