import { useEffect, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import Modal from './Modal';
import RecordForm, { requiredErrors } from './RecordForm';
import Tabs from './Tabs';
import Icon from './Icon';
import MotionAreaEditor from './MotionAreaEditor';
import { ErrorBanner, Notice } from './States';
import useRemote from '../hooks/useRemote';
import { useLocale } from '../i18n';
import { formatSpan } from '../i18n/formatters';
import { addressChanged, isStreamUrl } from '../shared/cameraUrl';
import { countZones, parseZones, stillRetentionChoices } from '../shared/motionZones';

export const NEW_CAMERA = {
  Name: '',
  Location: '',
  Hostname: '',
  OnvifPort: 80,
  Username: '',
  Password: '',
  MainStreamUrl: '',
  SubStreamUrl: '',
  RecordingMode: 'Continuous',
  AudioEnabled: false,
  MotionEnabled: true,
  MotionSensitivity: 50,
  MotionZones: null,
  StillRetentionHours: null,
  AnalysisEnabled: false,
  Active: true
};

/** Every detail of a camera: its address, its streams, and how to record it. Also adds a camera by hand. */
function CameraModal({ camera, onClose, onSaved }) {
  const { t } = useTranslation();
  const { locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const ids = useId();
  const [tab, setTab] = useState('connection');
  const [values, setValues] = useState(NEW_CAMERA);
  const [changePassword, setChangePassword] = useState(false);
  const [errors, setErrors] = useState({});
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(null);
  const [test, setTest] = useState(null);
  const [profiles, setProfiles] = useState(null);
  const isNew = !camera || !camera.Id;
  const info = useRemote(() => apiClient.getServerInfo(), [apiClient], { enabled: !!camera && !!apiClient });

  useEffect(() => {
    if (!camera) return;
    setValues({ ...NEW_CAMERA, ...camera, Password: '' });
    setChangePassword(false);
    setTab('connection');
    setErrors({});
    setError(null);
    setTest(null);
    setProfiles(null);
  }, [camera]);

  if (!camera) return null;
  const stored = !isNew && camera.HasPassword;
  const moved = stored && addressChanged(camera, values);
  const askPassword = !stored || changePassword || moved;
  const change = (patch) => {
    setValues((v) => ({ ...v, ...patch }));
    setErrors((e) => Object.fromEntries(Object.entries(e).filter(([k]) => !(k in patch))));
    setTest(null);
  };
  // Null tells the server to keep the stored password.
  const password = askPassword && !(moved && !changePassword && !values.Password) ? values.Password : null;

  const run = async (kind, action) => {
    setBusy(kind);
    setError(null);
    try {
      await action();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(null);
    }
  };

  const probe = () =>
    run('probe', async () => {
      const r = await apiClient.probeCamera({ CameraId: camera.Id || null, Hostname: values.Hostname, OnvifPort: values.OnvifPort, Username: values.Username || null, Password: values.Password || null });
      const found = (r.Profiles || []).filter((p) => p.Url);
      setProfiles(found);
      const bySize = [...found].sort((a, b) => b.Width * b.Height - a.Width * a.Height);
      change({
        Manufacturer: r.Manufacturer || values.Manufacturer,
        Model: r.Model || values.Model,
        FirmwareVersion: r.FirmwareVersion || values.FirmwareVersion,
        SerialNumber: r.SerialNumber || values.SerialNumber,
        Name: values.Name || [r.Manufacturer, r.Model].filter(Boolean).join(' '),
        MainStreamUrl: bySize.length ? bySize[0].Url : values.MainStreamUrl,
        SubStreamUrl: bySize.length > 1 ? bySize[bySize.length - 1].Url : ''
      });
    });

  const runTest = () =>
    run('test', async () => {
      setTest(await apiClient.testStream({ CameraId: camera.Id || null, Url: values.MainStreamUrl, Username: values.Username || null, Password: values.Password || null }));
    });

  const connection = [
    { name: 'Name', label: t('form.name'), required: true },
    { name: 'Location', label: t('cameras.location') },
    { name: 'Hostname', label: t('cameras.address'), mono: true, placeholder: '192.168.1.20' },
    { name: 'OnvifPort', label: t('cameras.onvifPort'), type: 'number', min: 1, max: 65535 },
    { name: 'Username', label: t('cameras.username') },
    ...(askPassword ? [{ name: 'Password', label: t('cameras.password'), type: 'password', help: moved ? t('cameras.passwordAgain') : null, required: moved }] : []),
    { name: 'MainStreamUrl', label: t('cameras.mainStream'), mono: true, wide: true, required: true, placeholder: 'rtsp://192.168.1.20:554/stream1' },
    { name: 'SubStreamUrl', label: t('cameras.subStream'), mono: true, wide: true, help: t('cameras.subStreamHelp') }
  ];
  const retention = info.data ? info.data.RecordingRetentionHours : null;
  const kept = retention ? formatSpan(retention, locale) : null;
  const watching = values.MotionEnabled || values.RecordingMode === 'Motion';
  const stillLabel = (h) => (h === null ? (kept ? t('cameras.stillRetention.all', { time: kept }) : t('cameras.stillRetention.allPlain')) : h === 0 ? t('cameras.stillRetention.none') : t('cameras.stillRetention.hours', { time: formatSpan(h, locale) }));
  const recording = [
    { name: 'Active', label: t('status.active'), type: 'bool' },
    { name: 'RecordingMode', label: t('cameras.recordingMode'), type: 'select', options: ['Continuous', 'Motion', 'Off'].map((m) => ({ value: m, label: t('enums.recordingMode.' + m) })) },
    {
      name: 'StillRetentionHours',
      label: t('cameras.stillRetention.label'),
      type: 'select',
      showIf: (v) => v.RecordingMode === 'Continuous',
      disabled: !watching,
      options: stillRetentionChoices(retention, values.StillRetentionHours).map((h) => ({ value: h === null ? '' : String(h), label: stillLabel(h) })),
      help: watching ? (kept ? t('cameras.stillRetention.help', { time: kept }) : t('cameras.stillRetention.helpPlain')) : t('cameras.stillRetention.needsMotion')
    },
    { name: 'AudioEnabled', label: t('cameras.audio'), type: 'bool', help: t('cameras.audioHelp') },
    { name: 'AnalysisEnabled', label: t('cameras.describe'), type: 'bool', help: t('cameras.describeHelp') }
  ];
  const motion = [
    { name: 'MotionEnabled', label: t('cameras.motion'), type: 'bool', disabled: values.RecordingMode === 'Motion', help: values.RecordingMode === 'Motion' ? t('cameras.motionNeeded') : null },
    { name: 'MotionSensitivity', label: t('cameras.sensitivity'), type: 'range', min: 1, max: 100, help: t('cameras.sensitivityHelp') }
  ];
  const changeRecording = (p) => {
    if ('StillRetentionHours' in p) return change({ StillRetentionHours: p.StillRetentionHours === null || p.StillRetentionHours === '' ? null : Number(p.StillRetentionHours) });
    return change(p.RecordingMode === 'Motion' ? { ...p, MotionEnabled: true } : p);
  };

  const save = (e) => {
    e.preventDefault();
    const found = requiredErrors(connection, values, t('form.required'));
    for (const name of ['MainStreamUrl', 'SubStreamUrl']) if (values[name] && !isStreamUrl(values[name])) found[name] = t('cameras.badUrl');
    if (countZones(parseZones(values.MotionZones)) < 1 && values.MotionZones) found.MotionZones = t('cameras.motionArea.empty');
    setErrors(found);
    if (found.MotionZones && Object.keys(found).length === 1) return setTab('motion');
    if (Object.keys(found).length) return setTab('connection');
    return run('save', async () => {
      const body = { ...values, Password: password, OnvifPort: Number(values.OnvifPort) || 80 };
      if (isNew) await apiClient.create('cameras', body);
      else await apiClient.update('cameras', camera.Id, body);
      notify('success', isNew ? 'form.created' : 'form.saved');
      onSaved();
    });
  };

  return (
    <Modal
      open
      onClose={onClose}
      size="full"
      title={isNew ? t('cameras.addByHand') : t('form.editTitle', { name: camera.Name })}
      footer={
        <>
          <button type="button" className="button button-secondary" onClick={runTest} disabled={!!busy || !isStreamUrl(values.MainStreamUrl)}>
            <Icon name="play" />
            {busy === 'test' ? t('common.working') : t('cameras.test')}
          </button>
          <button type="submit" form={ids + 'form'} className="button button-primary" disabled={!!busy}>
            {busy === 'save' ? t('common.saving') : t('common.save')}
          </button>
        </>
      }
    >
      <form id={ids + 'form'} onSubmit={save} noValidate className="stack">
        <Tabs
          tabs={[
            { id: 'connection', label: t('cameras.connection') },
            { id: 'recording', label: t('cameras.recording') },
            { id: 'motion', label: t('cameras.motionTab') }
          ]}
          active={tab}
          onChange={setTab}
          label={t('cameras.camera')}
        />
        {tab === 'connection' ? (
          <>
            <RecordForm fields={connection} values={values} errors={errors} disabled={!!busy} onChange={change} />
            <div className="button-row">
              <button type="button" className="button button-secondary button-sm" onClick={probe} disabled={!!busy || !values.Hostname}>
                <Icon name="refresh" />
                {busy === 'probe' ? t('common.working') : t('cameras.readStreams')}
              </button>
              {stored && !askPassword ? (
                <button type="button" className="button button-link button-sm" onClick={() => setChangePassword(true)}>
                  {t('cameras.changePassword')}
                </button>
              ) : null}
            </div>
            {profiles ? <Notice tone="success" icon="check" title={t('cameras.streamsFound', { count: profiles.length })} /> : null}
          </>
        ) : tab === 'recording' ? (
          <RecordForm fields={recording} values={values} disabled={!!busy} onChange={changeRecording} />
        ) : (
          <div className="camera-motion-layout">
            <RecordForm fields={motion} values={values} disabled={!!busy} onChange={(p) => change(p)} />
            <div className="stack">
              <MotionAreaEditor camera={camera} value={values.MotionZones} onChange={(zones) => change({ MotionZones: zones })} error={errors.MotionZones} disabled={!!busy} />
              {!watching ? <p className="help-text">{t('cameras.motionArea.off')}</p> : null}
            </div>
          </div>
        )}
        {test ? (
          <Notice tone={test.Success ? 'success' : 'danger'} icon={test.Success ? 'check' : 'alert'} title={test.Success ? t('cameras.testPassed') : t('cameras.testFailed')}>
            <span className="break-all">{test.Success ? [test.VideoCodec, test.Width + 'x' + test.Height, test.AudioCodec].filter(Boolean).join(', ') : test.Message}</span>
          </Notice>
        ) : null}
        {error ? <ErrorBanner error={error} /> : null}
      </form>
    </Modal>
  );
}

export default CameraModal;
