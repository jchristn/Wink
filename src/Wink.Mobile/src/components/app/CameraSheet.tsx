import { useRef, useState } from 'react';
import { Platform, View, type TextInput } from 'react-native';
import { useTranslation } from 'react-i18next';
import { isStreamUrl } from '@dashboard/shared/cameraUrl';
import type { Camera, CameraSignIn } from '@dashboard/shared/types';
import { useClient } from '@/auth/AuthContext';
import { AppText, BottomSheet, Button, FormActions, SwitchRow, TextField } from '@/components/ui';
import { useHome } from '@/data/HomeContext';
import { useAction } from '@/data/useAction';
import { CameraPreview } from '@/components/video/CameraPreview';
import { VideoFrame, VideoMessage } from '@/components/video/VideoFrame';
import { spacing } from '@/theme/typography';
import { ErrorBanner } from './ErrorBanner';

// The account of a camera is not the person's own. On iOS the content types below keep it out of the password manager.
const AUTOFILL = Platform.OS === 'android' ? 'off' : undefined;

export type CameraSheetMode = 'signIn' | 'rename';

interface Props {
  camera: Camera;
  mode: CameraSheetMode | null;
  onClose: () => void;
}

/** Make and model of a camera, or its address when those are not known yet. */
export function cameraModel(camera: Camera): string {
  return [camera.Manufacturer, camera.Model].filter(Boolean).join(' ') || camera.Hostname || '';
}

/** Name a camera and sign in to it, or change its name and location. */
export function CameraSheet({ camera, mode, onClose }: Props) {
  return mode ? <Form key={camera.Id + mode} camera={camera} mode={mode} onClose={onClose} /> : null;
}

function Form({ camera, mode, onClose }: Props & { mode: CameraSheetMode }) {
  const { t } = useTranslation();
  const client = useClient();
  const { refresh } = useHome();
  const { busy, error, run, clear } = useAction();
  const [name, setName] = useState(camera.Name);
  const [location, setLocation] = useState(camera.Location ?? '');
  const [username, setUsername] = useState(camera.Username ?? '');
  const [password, setPassword] = useState('');
  const passwordField = useRef<TextInput>(null);
  const [byUrl, setByUrl] = useState(false);
  const [url, setUrl] = useState(camera.MainStreamUrl ?? '');
  const [urlError, setUrlError] = useState<string | null>(null);
  const signIn = mode === 'signIn';
  // The details that the preview signs in with, and how often Show video was pressed.
  const [preview, setPreview] = useState<{ details: CameraSignIn; attempt: number } | null>(null);
  const showVideo = () => setPreview((p) => ({ details: { Username: username.trim() || undefined, Password: password || undefined }, attempt: (p?.attempt ?? 0) + 1 }));

  const save = async () => {
    if (signIn && byUrl && !isStreamUrl(url)) return setUrlError(t('mobile.setup.badUrl'));
    const done = await run(async () => {
      if (!signIn) await client.update<Camera>('cameras', camera.Id, { ...camera, Name: name.trim(), Location: location.trim() || null });
      else if (byUrl) await client.update<Camera>('cameras', camera.Id, { ...camera, Name: name.trim(), MainStreamUrl: url.trim(), Username: username.trim() || null, Password: password || null });
      else await client.signInCamera(camera.Id, { Name: name.trim(), Username: username.trim() || undefined, Password: password || undefined });
      await refresh();
    });
    if (done) onClose();
  };

  return (
    <BottomSheet
      open
      testID="camera-sheet"
      title={t(signIn ? 'mobile.setup.title' : 'mobile.camera.edit')}
      onClose={onClose}
      closeLabel={t('common.close')}
      footer={
        <FormActions>
          <Button label={t('common.cancel')} variant="ghost" onPress={onClose} />
          <Button testID="camera-save" label={t(signIn ? 'mobile.setup.submit' : 'common.save')} onPress={() => void save()} busy={busy} disabled={!name.trim()} />
        </FormActions>
      }
    >
      <ErrorBanner error={error} refusal={signIn && !byUrl ? t('cameras.signInFailed') : undefined} onDismiss={clear} />
      {signIn ? (
        <AppText muted style={{ marginBottom: spacing.lg }}>
          {t('mobile.setup.help', { model: cameraModel(camera) })}
        </AppText>
      ) : null}
      {signIn && !byUrl ? (
        <View style={{ marginBottom: spacing.lg, gap: spacing.sm }}>
          <VideoFrame testID="camera-preview">
            {preview ? <CameraPreview key={preview.attempt} cameraId={camera.Id} details={preview.details} attempt={preview.attempt} label={t('live.videoOf', { name: name || camera.Name })} /> : <VideoMessage icon="videocam-outline" text={t('cameras.previewHint')} />}
          </VideoFrame>
          <Button testID="camera-show-video" label={t('cameras.preview')} icon="eye-outline" variant="secondary" onPress={showVideo} disabled={busy} />
          <AppText variant="caption" muted>
            {t('cameras.previewHelp')}
          </AppText>
        </View>
      ) : null}
      <TextField testID="camera-name" label={t('form.name')} value={name} onChangeText={setName} placeholder={t('mobile.setup.namePlaceholder')} editable={!busy} />
      {signIn ? (
        <>
          <TextField testID="camera-username" label={t('mobile.setup.username')} value={username} onChangeText={setUsername} autoCapitalize="none" autoCorrect={false} autoComplete={AUTOFILL} textContentType="none" editable={!busy} returnKeyType="next" onSubmitEditing={() => passwordField.current?.focus()} />
          <TextField ref={passwordField} testID="camera-password" label={t('mobile.setup.password')} value={password} onChangeText={setPassword} secret revealLabel={t('login.show')} hideLabel={t('login.hide')} autoComplete={AUTOFILL} textContentType="oneTimeCode" editable={!busy} />
          <SwitchRow testID="camera-by-url" label={t('mobile.setup.byUrl')} hint={t('mobile.setup.byUrlHelp')} value={byUrl} onChange={setByUrl} disabled={busy} />
          {byUrl ? (
            <TextField
              testID="camera-url"
              label={t('mobile.setup.url')}
              value={url}
              error={urlError}
              onChangeText={(value) => {
                setUrl(value);
                setUrlError(null);
              }}
              placeholder="rtsp://192.168.1.20:554/stream1"
              autoCapitalize="none"
              autoCorrect={false}
              keyboardType="url"
              editable={!busy}
            />
          ) : null}
        </>
      ) : (
        <TextField label={t('cameras.location')} value={location} onChangeText={setLocation} placeholder={t('mobile.setup.locationPlaceholder')} editable={!busy} />
      )}
    </BottomSheet>
  );
}
