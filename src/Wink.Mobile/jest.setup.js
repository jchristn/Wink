// Native modules the app uses get in-memory fakes so tests run in Node.
require('react-native-gesture-handler/jestSetup');

jest.mock('expo-secure-store', () => {
  const store = new Map();
  return {
    AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY: 'AFTER_FIRST_UNLOCK_THIS_DEVICE_ONLY',
    getItemAsync: jest.fn(async (key) => store.get(key) ?? null),
    setItemAsync: jest.fn(async (key, value) => void store.set(key, value)),
    deleteItemAsync: jest.fn(async (key) => void store.delete(key)),
    __store: store,
  };
});
jest.mock('expo-localization', () => ({ getLocales: () => [{ languageTag: 'en-US' }] }));
jest.mock('expo-splash-screen', () => ({ preventAutoHideAsync: jest.fn(async () => undefined), hideAsync: jest.fn(async () => undefined) }));
// The native video player. Tests drive it through `__players`, newest last.
jest.mock('expo-video', () => {
  const { useState } = require('react');
  const players = [];
  const create = (source, setup) => {
    const listeners = {};
    const player = { source, currentTime: 0, playing: false, muted: false, status: source ? 'readyToPlay' : 'idle' };
    player.addListener = (name, fn) => {
      (listeners[name] ??= new Set()).add(fn);
      return { remove: () => listeners[name].delete(fn) };
    };
    player.emit = (name, event) => [...(listeners[name] ?? [])].forEach((fn) => fn(event));
    const setPlaying = (on) => {
      player.playing = on;
      player.emit('playingChange', { isPlaying: on });
    };
    player.play = () => setPlaying(true);
    player.pause = () => setPlaying(false);
    player.replaceAsync = jest.fn(async (next) => {
      player.source = next;
    });
    setup?.(player);
    players.push(player);
    return player;
  };
  return { useVideoPlayer: (source, setup) => useState(() => create(source, setup))[0], VideoView: 'VideoView', __players: players };
});
jest.mock('expo-local-authentication', () => ({
  SecurityLevel: { NONE: 0, SECRET: 1 },
  getEnrolledLevelAsync: jest.fn(async () => 1),
  authenticateAsync: jest.fn(async () => ({ success: true })),
}));
jest.mock('expo-media-library', () => ({ requestPermissionsAsync: jest.fn(async () => ({ granted: true })), Asset: { create: jest.fn(async () => ({})) } }));
jest.mock('expo-sharing', () => ({ shareAsync: jest.fn(async () => undefined) }));
jest.mock('expo-file-system', () => {
  class File {
    constructor(...parts) {
      this.uri = parts.map((p) => p.uri ?? p).join('/');
    }
    static downloadFileAsync = jest.fn(async (_url, target) => target);
  }
  class Directory extends File {
    exists = false;
    create() {}
    delete() {}
  }
  return { File, Directory, Paths: { cache: 'file:///cache' } };
});
jest.mock('expo-file-system/legacy', () => ({
  createDownloadResumable: jest.fn((url, fileUri, _options, progress) => ({
    downloadAsync: jest.fn(async () => {
      progress?.({ totalBytesWritten: 50, totalBytesExpectedToWrite: 100 });
      return { uri: fileUri, status: 200 };
    }),
  })),
}));
// The swipe needs the UI thread; a plain stand-in shows the row with its actions after it.
jest.mock('react-native-gesture-handler/ReanimatedSwipeable', () => {
  const React = require('react');
  const { View } = require('react-native');
  const Swipeable = React.forwardRef(function Swipeable({ children, renderRightActions }, ref) {
    React.useImperativeHandle(ref, () => ({ close() {}, openLeft() {}, openRight() {}, reset() {} }));
    return React.createElement(View, null, children, renderRightActions ? renderRightActions() : null);
  });
  return { __esModule: true, default: Swipeable };
});
jest.mock('@react-native-community/datetimepicker', () => ({ __esModule: true, default: 'DateTimePicker', DateTimePickerAndroid: { open: jest.fn() } }));
jest.mock('react-native-safe-area-context', () => require('react-native-safe-area-context/jest/mock').default);
jest.mock('react-native-worklets', () => require('react-native-worklets/src/mock'));
jest.mock('react-native-reanimated', () => require('react-native-reanimated/mock'));

// A phone. Tests that need a tablet set their own size.
require('react-native').Dimensions.set({ window: { width: 390, height: 844, scale: 3, fontScale: 1 }, screen: { width: 390, height: 844, scale: 3, fontScale: 1 } });
