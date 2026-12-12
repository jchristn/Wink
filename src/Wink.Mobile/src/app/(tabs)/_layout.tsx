import Ionicons from '@expo/vector-icons/Ionicons';
import { Tabs } from 'expo-router';
import type { ComponentProps } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '@/auth/AuthContext';
import { useColors } from '@/theme';

type IconName = ComponentProps<typeof Ionicons>['name'];
const icon = (name: IconName) =>
  function TabIcon({ color, size }: { color: ComponentProps<typeof Ionicons>['color']; size: number }) {
    return <Ionicons name={name} color={color} size={size} />;
  };

/** Cameras, events, recordings, and settings. Tabs a person has no permission for are hidden. */
export default function TabsLayout() {
  const { t } = useTranslation();
  const c = useColors();
  const { can } = useAuth();
  return (
    <Tabs
      screenOptions={{
        headerStyle: { backgroundColor: c.surface },
        headerTintColor: c.text,
        tabBarStyle: { backgroundColor: c.surface, borderTopColor: c.border },
        tabBarActiveTintColor: c.primary,
        tabBarInactiveTintColor: c.muted,
        sceneStyle: { backgroundColor: c.bg },
      }}
    >
      <Tabs.Screen name="index" options={{ title: t('nav.cameras'), tabBarIcon: icon('videocam-outline') }} />
      <Tabs.Screen name="events" options={{ title: t('nav.events'), tabBarIcon: icon('pulse-outline'), href: can('Event', 'Read') ? undefined : null }} />
      <Tabs.Screen name="recordings" options={{ title: t('nav.recordings'), tabBarIcon: icon('film-outline'), href: can('Recording', 'Read') ? undefined : null }} />
      <Tabs.Screen name="settings" options={{ title: t('nav.settings'), tabBarIcon: icon('settings-outline') }} />
    </Tabs>
  );
}
