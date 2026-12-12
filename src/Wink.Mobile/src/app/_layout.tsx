import { restoreLocale } from '@/i18n';
import { Stack } from 'expo-router';
import * as SplashScreen from 'expo-splash-screen';
import { StatusBar } from 'expo-status-bar';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { AuthProvider, useAuth } from '@/auth/AuthContext';
import { CamerasProvider } from '@/data/CamerasContext';
import { useColors } from '@/theme';

SplashScreen.preventAutoHideAsync().catch(() => undefined);

/** Screens for signed-in people exist only while there is a session, so a link can never open one without it. */
function Screens() {
  const { t } = useTranslation();
  const c = useColors();
  const { isLoading, client } = useAuth();

  useEffect(() => {
    if (!isLoading) SplashScreen.hideAsync().catch(() => undefined);
  }, [isLoading]);
  if (isLoading) return null;

  const signedIn = !!client;
  const stack = (
    <Stack screenOptions={{ headerStyle: { backgroundColor: c.surface }, headerTintColor: c.text, contentStyle: { backgroundColor: c.bg } }}>
      <Stack.Protected guard={!signedIn}>
        <Stack.Screen name="sign-in" options={{ headerShown: false }} />
      </Stack.Protected>
      <Stack.Protected guard={signedIn}>
        <Stack.Screen name="(tabs)" options={{ headerShown: false, title: t('nav.home') }} />
        <Stack.Screen name="camera/[id]" options={{ title: t('cameras.camera') }} />
        <Stack.Screen name="event/[id]" options={{ title: t('enums.resourceType.Event') }} />
        <Stack.Screen name="recording/[id]" options={{ title: t('enums.resourceType.Recording') }} />
      </Stack.Protected>
    </Stack>
  );
  return signedIn ? <CamerasProvider>{stack}</CamerasProvider> : stack;
}

export default function RootLayout() {
  const [ready, setReady] = useState(false);
  useEffect(() => {
    restoreLocale().finally(() => setReady(true));
  }, []);
  if (!ready) return null;
  return (
    <SafeAreaProvider>
      <StatusBar style="auto" />
      <AuthProvider>
        <Screens />
      </AuthProvider>
    </SafeAreaProvider>
  );
}
