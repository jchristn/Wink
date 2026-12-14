import { restoreLocale } from '@/i18n';
import { Stack, ThemeProvider as NavigationThemeProvider } from 'expo-router';
import * as SplashScreen from 'expo-splash-screen';
import { StatusBar } from 'expo-status-bar';
import { useEffect, useState } from 'react';
import { StyleSheet } from 'react-native';
import { GestureHandlerRootView } from 'react-native-gesture-handler';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { AuthProvider, useAuth } from '@/auth/AuthContext';
import { LockProvider } from '@/auth/LockContext';
import { AutoRefreshProvider } from '@/data/AutoRefreshContext';
import { HomeProvider } from '@/data/HomeContext';
import { NotificationsProvider } from '@/notifications/NotificationsProvider';
import { navigationTheme } from '@/navigation/navigationTheme';
import { SidebarPreferenceProvider } from '@/navigation/SidebarPreferenceProvider';
import { ThemeProvider, useTheme } from '@/theme/ThemeContext';

SplashScreen.preventAutoHideAsync().catch(() => undefined);

/** Screens for signed-in people exist only while there is a session, so a link can never open one without it. */
function Screens() {
  const { colors, dark } = useTheme();
  const { status } = useAuth();
  useEffect(() => {
    if (status !== 'loading') SplashScreen.hideAsync().catch(() => undefined);
  }, [status]);
  if (status === 'loading') return null;

  const signedIn = status === 'signedIn';
  const stack = (
    <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: colors.background } }}>
      <Stack.Protected guard={signedIn}>
        <Stack.Screen name="(app)" />
      </Stack.Protected>
      <Stack.Protected guard={status === 'unreachable'}>
        <Stack.Screen name="unreachable" />
      </Stack.Protected>
      <Stack.Protected guard={status === 'signedOut'}>
        <Stack.Screen name="sign-in" />
      </Stack.Protected>
    </Stack>
  );
  return (
    <NavigationThemeProvider value={navigationTheme(colors, dark)}>
      <StatusBar style={dark ? 'light' : 'dark'} />
      <LockProvider active={signedIn}>{signedIn ? (
          <AutoRefreshProvider>
            <HomeProvider>
              <NotificationsProvider>{stack}</NotificationsProvider>
            </HomeProvider>
          </AutoRefreshProvider>
        ) : stack}</LockProvider>
    </NavigationThemeProvider>
  );
}

export default function RootLayout() {
  const [ready, setReady] = useState(false);
  useEffect(() => {
    restoreLocale().finally(() => setReady(true));
  }, []);
  if (!ready) return null;
  return (
    <GestureHandlerRootView style={styles.fill}>
      <SafeAreaProvider>
        <ThemeProvider>
          <SidebarPreferenceProvider>
            <AuthProvider>
              <Screens />
            </AuthProvider>
          </SidebarPreferenceProvider>
        </ThemeProvider>
      </SafeAreaProvider>
    </GestureHandlerRootView>
  );
}

const styles = StyleSheet.create({ fill: { flex: 1 } });
