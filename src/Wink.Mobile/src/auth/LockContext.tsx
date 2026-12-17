import * as LocalAuthentication from 'expo-local-authentication';
import { useFocusEffect } from 'expo-router';
import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { AppState, Modal, Platform, StyleSheet, View, type AppStateStatus } from 'react-native';
import { useTranslation } from 'react-i18next';
import { Glyph } from '@/components/app/Logo';
import { AppText, Button } from '@/components/ui';
import { MODAL_ORIENTATIONS } from '@/components/ui/modalOrientations';
import { lockTransition } from '@/lib/lockPolicy';
import { PREF_KEYS, readPref, writePref } from '@/storage/session';
import { useTheme } from '@/theme/ThemeContext';
import { spacing } from '@/theme/typography';

interface LockValue {
  enabled: boolean;
  /** Whether the device has a face, finger, or passcode set up. */
  available: boolean;
  /** Turning the lock on or off asks for it first. */
  setEnabled: (on: boolean) => Promise<void>;
}

const LockContext = createContext<LockValue>({ enabled: false, available: false, setEnabled: async () => undefined });
const PasswordFormContext = createContext<(open: boolean) => void>(() => undefined);

/**
 * True for the app states in which the system may take a picture of the screen for the app switcher.
 *
 * Filling in a saved password also takes the app out of the front, while the system asks for the face or finger: to
 * `inactive` on iOS, and to `background` on Android. The cover would take the focus from the password field, and the
 * system would then have no field to fill. A password form is therefore covered only in the background on iOS.
 */
export function hidesContent(state: AppStateStatus, passwordForm: boolean): boolean {
  if (passwordForm) return Platform.OS === 'ios' && state === 'background';
  return state === 'inactive' || state === 'background';
}

/**
 * Covers the app, with any open sheet, while it is not in front, so the app switcher shows no camera picture. On Android
 * that picture can be taken before JavaScript runs: plugins/withAndroidRecentsPrivacy covers that case.
 *
 * With the optional lock, the cover stays until the person shows a face or finger, or enters the passcode. The app stays
 * mounted under it, so nothing that was open is lost.
 */
export function LockProvider({ active, children }: { active: boolean; children: ReactNode }) {
  const { t } = useTranslation();
  const { colors } = useTheme();
  const [enabled, setEnabledState] = useState<boolean | null>(null);
  const [available, setAvailable] = useState(false);
  const [locked, setLocked] = useState(true);
  const [appState, setAppState] = useState(AppState.currentState);
  const [passwordForm, setPasswordForm] = useState(false);
  const hidden = hidesContent(appState, passwordForm);
  const state = useRef({ locked: true, prompting: false, wentBackground: false });

  useEffect(() => {
    readPref(PREF_KEYS.lock).then((saved) => setEnabledState(saved === 'on'));
    LocalAuthentication.getEnrolledLevelAsync()
      .then((level) => setAvailable(level !== LocalAuthentication.SecurityLevel.NONE))
      .catch(() => undefined);
  }, []);

  useEffect(() => {
    const subscription = AppState.addEventListener('change', setAppState);
    return () => subscription.remove();
  }, []);

  const ask = useCallback(async (): Promise<boolean> => {
    if (state.current.prompting) return false;
    state.current.prompting = true;
    try {
      return (await LocalAuthentication.authenticateAsync({ promptMessage: t('mobile.lock.prompt'), cancelLabel: t('common.cancel') })).success;
    } catch {
      return false;
    } finally {
      state.current.prompting = false;
    }
  }, [t]);

  const unlock = useCallback(async () => {
    if (!state.current.locked || !(await ask())) return;
    state.current.locked = false;
    setLocked(false);
  }, [ask]);

  const on = active && enabled === true;
  useEffect(() => {
    if (!on) return undefined;
    void unlock();
    const subscription = AppState.addEventListener('change', (next) => {
      const step = lockTransition(next, state.current.locked, state.current.wentBackground);
      state.current.wentBackground = step.wentBackground;
      if (step.lock) {
        state.current.locked = true;
        setLocked(true);
      }
      if (step.prompt) void unlock();
    });
    return () => subscription.remove();
  }, [on, unlock]);

  const setEnabled = useCallback(
    async (next: boolean) => {
      if (!(await ask())) return;
      state.current.locked = false;
      setLocked(false);
      setEnabledState(next);
      await writePref(PREF_KEYS.lock, next ? 'on' : 'off');
    },
    [ask]
  );

  const value = useMemo(() => ({ enabled: enabled === true, available, setEnabled }), [enabled, available, setEnabled]);
  return (
    <LockContext.Provider value={value}>
      <PasswordFormContext.Provider value={setPasswordForm}>{enabled === null ? null : children}</PasswordFormContext.Provider>
      <Modal supportedOrientations={MODAL_ORIENTATIONS} visible={hidden || (on && locked)} animationType="none" statusBarTranslucent onRequestClose={() => undefined}>
        <View testID="cover" style={[styles.fill, { backgroundColor: colors.background }]}>
          <Glyph size={96} />
          {on && locked && !hidden ? (
            <>
              <AppText variant="heading" accessibilityRole="header">
                {t('mobile.lock.title')}
              </AppText>
              <Button testID="unlock" label={t('mobile.lock.unlock')} icon="lock-open-outline" onPress={() => void unlock()} />
            </>
          ) : null}
        </View>
      </Modal>
    </LockContext.Provider>
  );
}

export function useLock(): LockValue {
  return useContext(LockContext);
}

/** For a screen that asks for the person's password: keeps the cover away while the system fills in a saved one. */
export function usePasswordForm(): void {
  const setOpen = useContext(PasswordFormContext);
  useFocusEffect(
    useCallback(() => {
      setOpen(true);
      return () => setOpen(false);
    }, [setOpen])
  );
}

const styles = StyleSheet.create({ fill: { flex: 1, alignItems: 'center', justifyContent: 'center', gap: spacing.lg, padding: spacing.xl } });
