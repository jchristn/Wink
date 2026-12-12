import { useEffect, useId, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import Modal from './Modal';
import RecordForm, { requiredErrors } from './RecordForm';
import Tabs from './Tabs';
import Icon from './Icon';
import { ErrorBanner, LoadingState, Notice } from './States';
import { addressChanged, isStreamUrl } from '../shared/cameraUrl';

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
  RetentionDays: 14,
  AudioEnabled: false,
  MotionEnabled: true,
  MotionSensitivity: 50,
  AnalysisEnabled: false,
  Active: true
};

/** Cameras that answered on the local network. */
function Discovery({ onPick }) {
  const { t } = useTranslation();
  const { apiClient } = useAuth();
  const [state, setState] = useState({ loading: true, error: null, found: [] });

  const run = async () => {
    setState({ loading: true, error: null, found: [] });
    try {
      const r = await apiClient.discoverCameras();
      setState({ loading: false, error: null, found: r.Objects || [] });
    } catch (error) {
      setState({ loading: false, error, found: [] });
    }
  };
  useEffect(() => {
    run();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [apiClient]);

  return (
    <section className="discovery" aria-label={t('cameras.found')}>
      <div className="panel-header">
        <h3 className="section-label">{t('cameras.found')}</h3>
        <button type="button" className="button button-secondary button-sm" onClick={run} disabled={state.loading}>
          <Icon name="search" />
          {t('cameras.searchAgain')}
        </button>
      </div>
      {state.loading ? <LoadingState compact label={t('cameras.searching')} /> : null}
      {state.error ? <ErrorBanner error={state.error} /> : null}
      {!state.loading && !state.error && !state.found.length ? <p className="muted">{t('cameras.noneFound')}</p> : null}
      <ul className="discovery-list">
        {state.found.map((c) => (
          <li key={c.Hostname + ':' + c.OnvifPort}>
            <div>
              <strong>{c.Name || c.Hostname}</strong>
              <span className="muted mono">{c.Hostname + ':' + c.OnvifPort + (c.Hardware ? ' ' + c.Hardware : '')}</span>
            </div>
            {c.AlreadyAdded ? (
              <span className="badge badge-neutral">{t('cameras.alreadyAdded')}</span>
            ) : (
              <button type="button" className="button button-secondary button-sm" onClick={() => onPick(c)}>
                {t('cameras.use')}
              </button>
            )}
          </li>
        ))}
      </ul>
    </section>
  );
}

/** Add or change a camera: find it, read its streams over ONVIF, test the stream, then choose how to record. */
function CameraModal({ camera, onClose, onSaved }) {
  const { t } = useTranslation();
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
    ...(askPassword ? [{ name: 'Password', label: t('login.password'), type: 'password', help: moved ? t('cameras.passwordAgain') : null, required: moved }] : []),
    { name: 'MainStreamUrl', label: t('cameras.mainStream'), mono: true, wide: true, required: true, placeholder: 'rtsp://192.168.1.20:554/stream1' },
    { name: 'SubStreamUrl', label: t('cameras.subStream'), mono: true, wide: true, help: t('cameras.subStreamHelp') }
  ];
  const recording = [
    { name: 'Active', label: t('status.active'), type: 'bool' },
    { name: 'RecordingMode', label: t('cameras.recordingMode'), type: 'select', options: ['Continuous', 'Motion', 'Off'].map((m) => ({ value: m, label: t('enums.recordingMode.' + m) })) },
    { name: 'RetentionDays', label: t('cameras.retentionDays'), type: 'number', min: 1, max: 3650 },
    { name: 'AudioEnabled', label: t('cameras.audio'), type: 'bool', help: t('cameras.audioHelp') },
    { name: 'MotionEnabled', label: t('cameras.motion'), type: 'bool', disabled: values.RecordingMode === 'Motion' },
    { name: 'MotionSensitivity', label: t('cameras.sensitivity'), type: 'range', min: 1, max: 100 },
    { name: 'AnalysisEnabled', label: t('cameras.describe'), type: 'bool', help: t('cameras.describeHelp') }
  ];

  const save = (e) => {
    e.preventDefault();
    const found = requiredErrors(connection, values, t('form.required'));
    for (const name of ['MainStreamUrl', 'SubStreamUrl']) if (values[name] && !isStreamUrl(values[name])) found[name] = t('cameras.badUrl');
    setErrors(found);
    if (Object.keys(found).length) return setTab('connection');
    return run('save', async () => {
      const body = { ...values, Password: password, OnvifPort: Number(values.OnvifPort) || 80, RetentionDays: Number(values.RetentionDays) || 14 };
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
      size="lg"
      title={isNew ? t('cameras.add') : t('form.editTitle', { name: camera.Name })}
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
            { id: 'recording', label: t('cameras.recording') }
          ]}
          active={tab}
          onChange={setTab}
          label={t('cameras.camera')}
        />
        {tab === 'connection' ? (
          <>
            {isNew ? <Discovery onPick={(c) => change({ Hostname: c.Hostname, OnvifPort: c.OnvifPort, Name: values.Name || c.Name || '', Location: values.Location || c.Location || '' })} /> : null}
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
        ) : (
          <RecordForm fields={recording} values={values} disabled={!!busy} onChange={(p) => change(p.RecordingMode === 'Motion' ? { ...p, MotionEnabled: true } : p)} />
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
