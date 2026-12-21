import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { useLocale } from '../i18n';
import { formatBytes, formatDate, formatLength, formatSpan, formatTime } from '../i18n/formatters';
import PageHeader from '../components/PageHeader';
import ActionMenu from '../components/ActionMenu';
import ConfirmModal from '../components/ConfirmModal';
import DayTimeline from '../components/DayTimeline';
import Icon from '../components/Icon';
import QualityPicker, { useVideoQuality } from '../components/QualityPicker';
import RangePanel from '../components/RangePanel';
import { EmptyState, ErrorBanner, LoadingState } from '../components/States';
import useCameras from '../hooks/useCameras';
import useFootagePlayer from '../hooks/useFootagePlayer';
import { useAutoRefreshTick } from '../context/AutoRefreshContext';
import usePersistedState from '../hooks/usePersistedState';
import useRemote from '../hooks/useRemote';
import { addDays, dayKey, dayRange, isDayKey } from '../shared/localDay';
import { adjacentEvent, EVENT_LEAD_MS, mergeRanges } from '../shared/playback';
import { describeError } from '../utils/errors';
import { clamp, fitRange, followView, zoomView } from '../utils/timeline';

const RATES = [0.5, 1, 2, 4, 8, 16];
const STEP_MS = 10000;
const ms = (value) => new Date(value).getTime();

/** Recorded video of one camera, a day at a time: watch it, save parts of it, and delete it. */
function FootageView() {
  const { t, locale } = useLocale();
  const { apiClient } = useAuth();
  const { notify } = useToast();
  const [params, setParams] = useSearchParams();
  const [lastCamera, setLastCamera] = usePersistedState('wink.footage.camera', null);
  const [muted, setMuted] = usePersistedState('wink.footage.muted', true);
  const { cameras, data: camerasLoaded, error: camerasError, reload: reloadCameras } = useCameras();
  const info = useRemote(() => apiClient.getServerInfo(), [apiClient]).data;
  const settings = useRemote(() => apiClient.getSettings(), [apiClient]).data;
  const { Clips: clipSettings = {}, Recording: recordingSettings = {} } = (settings && settings.Settings) || {};
  const maxMinutes = clipSettings.MaxMinutes || 0;
  const segmentMs = (recordingSettings.SegmentSeconds || 60) * 1000;

  const wantedCamera = params.get('camera') || lastCamera;
  const camera = cameras.find((c) => c.Id === wantedCamera) || cameras.find((c) => !c.IsNew) || cameras[0] || null;
  const cameraId = camera && camera.Id;
  const today = dayKey(new Date());
  const eventId = params.get('event');
  const at = params.get('at') && !Number.isNaN(ms(params.get('at'))) ? ms(params.get('at')) : null;
  const key = at !== null ? dayKey(at) : isDayKey(params.get('day')) ? params.get('day') : today;
  const isToday = key === today;

  const day = useMemo(() => {
    const { from, to } = dayRange(key);
    return { from: from.getTime(), to: to.getTime() };
  }, [key]);
  const [view, setView] = useState(day);
  const [selection, setSelection] = useState(null);
  const [confirm, setConfirm] = useState(null);
  const [deleteError, setDeleteError] = useState(null);
  const stage = useRef(null);

  const wanted = cameraId + ' ' + key;
  const remote = useRemote(
    async () => ({ ...(await apiClient.getTimeline(cameraId, new Date(day.from), new Date(day.to))), key: wanted }),
    [apiClient, wanted],
    { enabled: !!cameraId }
  );
  // The answer for another day or camera stays until the new one arrives, and must not be shown for this one.
  const timeline = remote.data && remote.data.key === wanted ? remote.data : null;
  const { reload, setData } = remote;
  useAutoRefreshTick(useCallback(() => {
    if (isToday && cameraId) reload();
  }, [isToday, cameraId, reload]));
  const spans = useMemo(() => mergeRanges(timeline ? timeline.Spans : [], 3000), [timeline]);
  const events = useMemo(() => (timeline ? [...timeline.Events].sort((a, b) => ms(a.StartUtc) - ms(b.StartUtc)) : []), [timeline]);

  // The event this page was opened for, from the events list: it may start on the day before the video shown.
  const linked = useRemote(() => apiClient.get('events', eventId), [apiClient, eventId], { enabled: !!eventId });
  const forEvent = eventId ? events.find((e) => e.Id === eventId) || (linked.data && linked.data.Id === eventId ? linked.data : null) : null;
  const [reviewing, setReviewing] = useState(null);
  const setLinked = linked.setData;
  const review = async (event) => {
    setReviewing(event.Id);
    try {
      const next = await apiClient.acknowledgeEvent(event.Id, !event.Acknowledged);
      setData((d) => (d && d.Events ? { ...d, Events: d.Events.map((e) => (e.Id === next.Id ? { ...e, ...next } : e)) } : d));
      setLinked((d) => (d && d.Id === next.Id ? { ...d, ...next } : d));
    } catch (err) {
      notify('error', 'form.failed', {}, describeError(t, err));
    } finally {
      setReviewing(null);
    }
  };

  const change = useCallback(
    (values) => {
      const next = { camera: cameraId, day: key, ...values };
      // The event stays while the camera does.
      if (eventId && next.camera === cameraId) next.event = eventId;
      setParams(Object.fromEntries(Object.entries(next).filter(([, v]) => v)), { replace: true });
    },
    [cameraId, key, eventId, setParams]
  );

  const refreshSpans = async () => {
    const fresh = await apiClient.getTimeline(cameraId, new Date(day.from), new Date(day.to));
    setData({ ...fresh, key: wanted });
    return mergeRanges(fresh.Spans, 3000);
  };
  // What to play as soon as the timeline of another day has arrived.
  const arrival = useRef(null);
  const onEnd = () => {
    if (isToday) return notify('info', 'footage.newest');
    arrival.current = { time: day.to, play: true };
    change({ day: addDays(key, 1) });
    return undefined;
  };
  const [quality, setQuality] = useVideoQuality();
  const player = useFootagePlayer({ cameraId, spans, refreshSpans, onEnd, quality });
  const { time, seek, state } = player;

  useEffect(() => {
    if (cameraId) setLastCamera(cameraId);
  }, [cameraId, setLastCamera]);

  useEffect(() => {
    setView(day);
    setSelection(null);
  }, [day, cameraId]);

  // A day opens at the requested moment, just before the newest video today, or at the first video of an earlier day.
  const opened = useRef(null);
  useEffect(() => {
    if (!timeline || (opened.current === wanted && at === null)) return;
    opened.current = wanted;
    const first = arrival.current;
    arrival.current = null;
    if (at !== null) {
      seek(at, { play: true });
      setView((v) => followView(zoomView(v, day, 3600000 / (day.to - day.from), at), day, at));
      change({ day: key });
    } else if (first) seek(first.time, { play: first.play });
    else if (spans.length) {
      const last = spans[spans.length - 1];
      seek(isToday ? Math.max(ms(last.StartUtc), ms(last.EndUtc) - 60000) : ms(spans[0].StartUtc), { play: false });
    }
  }, [timeline, wanted, at, spans, seek, isToday, change, key, day]);

  // One playlist can run past midnight. The page goes on to the next day while the video keeps playing.
  useEffect(() => {
    if (!player.playing || time === null || time < day.to || isToday) return;
    const next = addDays(key, 1);
    opened.current = cameraId + ' ' + next;
    change({ day: next });
  }, [time, player.playing, day, isToday, key, cameraId, change]);

  // Keep the moment being played in sight.
  useEffect(() => {
    if (time !== null && player.playing) setView((v) => followView(v, day, time));
  }, [time, day, player.playing]);

  const jump = (moment, play) => {
    seek(clamp(moment, day.from, day.to - 1000), play === undefined ? {} : { play });
    setView((v) => followView(v, day, clamp(moment, day.from, day.to - 1000)));
  };
  const step = (delta) => time !== null && jump(time + delta);
  const toEvent = (direction) => {
    const event = adjacentEvent(events, time === null ? day.from : time + (direction === 1 ? EVENT_LEAD_MS : 0), direction);
    if (event) jump(ms(event.StartUtc) - EVENT_LEAD_MS);
  };

  const select = () => {
    const around = time === null ? (spans.length ? ms(spans[0].StartUtc) : day.from) : time;
    const next = fitRange(around - 15000, around + 45000, day);
    setSelection(next);
    setView((v) => (v.to - v.from > 2 * 3600000 ? zoomView(v, day, (10 * 60000) / (v.to - v.from), around) : v));
  };

  const remove = async () => {
    try {
      await apiClient.deleteVideo(cameraId, new Date(confirm.from), new Date(confirm.to));
      setConfirm(null);
      setSelection(null);
      notify('success', 'footage.deleted');
      opened.current = null;
      await reload();
    } catch (err) {
      setDeleteError(describeError(t, err));
    }
  };
  const askDelete = (range) => {
    setDeleteError(null);
    setConfirm(range);
  };

  const onStageKey = (e) => {
    if (/^(INPUT|SELECT|TEXTAREA)$/.test(e.target.tagName) || e.ctrlKey || e.metaKey || e.altKey) return;
    const actions = { k: player.toggle, j: () => step(-STEP_MS), l: () => step(STEP_MS), p: () => toEvent(-1), n: () => toEvent(1) };
    if (e.target.tagName !== 'BUTTON') actions[' '] = player.toggle;
    const action = actions[e.key];
    if (!action) return;
    e.preventDefault();
    action();
  };

  const fullscreen = () => {
    if (document.fullscreenElement) document.exitFullscreen();
    else if (stage.current && stage.current.requestFullscreen) stage.current.requestFullscreen();
    else if (player.video.current && player.video.current.webkitEnterFullscreen) player.video.current.webkitEnterFullscreen();
  };

  const header = (
    <PageHeader
      title={t('nav.recordings')}
      refresh={15}
      summary={info ? t('storage.videoKept', { time: formatSpan(info.RecordingRetentionHours, locale) }) + ' ' + (info.ClipRetentionDays ? t('storage.clipsKept', { time: formatSpan(info.ClipRetentionDays * 24, locale) }) : t('storage.clipsKeptForGood')) : t('footage.summary')}
    />
  );
  if (!camera) {
    return (
      <div className="view">
        {header}
        {camerasError ? <ErrorBanner error={camerasError} onRetry={reloadCameras} /> : null}
        {!camerasLoaded && !camerasError ? <LoadingState /> : null}
        {camerasLoaded ? (
          <section className="panel">
            <EmptyState icon="video" title={t('cameras.none')} message={t('cameras.noneHelp')}>
              <Link to="/dashboard/cameras" className="button button-primary">
                {t('cameras.all')}
              </Link>
            </EmptyState>
          </section>
        ) : null}
      </div>
    );
  }

  const oldest = timeline && timeline.OldestUtc ? dayKey(timeline.OldestUtc) : undefined;
  const empty = timeline && !spans.length;
  const busy = state === 'loading' || (player.waiting && player.playing);

  return (
    <div className="view view-wide footage">
      {header}
      <div className="footage-bar">
        <select className="footage-camera" value={cameraId} onChange={(e) => change({ camera: e.target.value })} aria-label={t('cameras.camera')}>
          {cameras.map((c) => (
            <option key={c.Id} value={c.Id}>
              {c.Name}
            </option>
          ))}
        </select>
        <div className="day-picker" role="group" aria-label={t('footage.day')}>
          <button type="button" className="icon-button" onClick={() => change({ day: addDays(key, -1) })} disabled={!!oldest && key <= oldest} aria-label={t('footage.previousDay')} title={t('footage.previousDay')}>
            <Icon name="chevronLeft" className="flip-rtl" />
          </button>
          <input type="date" value={key} max={today} min={oldest && oldest < key ? oldest : undefined} onChange={(e) => isDayKey(e.target.value) && e.target.value <= today && change({ day: e.target.value })} aria-label={t('footage.day')} />
          <button type="button" className="icon-button" onClick={() => change({ day: addDays(key, 1) })} disabled={key >= today} aria-label={t('footage.nextDay')} title={t('footage.nextDay')}>
            <Icon name="chevronRight" className="flip-rtl" />
          </button>
        </div>
        {isToday ? null : (
          <button type="button" className="button button-secondary" onClick={() => change({ day: today })}>
            {t('footage.today')}
          </button>
        )}
        <span className="footage-size muted">{timeline && timeline.SizeBytes ? t('footage.daySize', { size: formatBytes(timeline.SizeBytes, locale) }) : null}</span>
        <ActionMenu label={t('footage.dayMenu')} items={[{ id: 'delete', label: t('footage.deleteDay'), icon: 'trash', danger: true, disabled: !spans.length, onClick: () => askDelete({ ...day, whole: true }) }]} />
      </div>
      {remote.error ? <ErrorBanner error={remote.error} onRetry={reload} /> : null}
      {forEvent ? (
        <div className="footage-event-bar" role="region" aria-label={t('footage.openedEvent')}>
          <Icon name={forEvent.EventType === 'CameraOffline' ? 'alert' : 'activity'} />
          <span className="footage-event-what">
            <strong>{t('enums.eventType.' + forEvent.EventType)}</strong>
            <span className="muted">{formatDate(forEvent.StartUtc, locale, { dateStyle: 'medium' }) + ', ' + formatTime(forEvent.StartUtc, locale)}</span>
          </span>
          {forEvent.Acknowledged ? <span className="footage-event-done">{t('events.reviewed')}</span> : null}
          <button type="button" className={'button ' + (forEvent.Acknowledged ? 'button-secondary' : 'button-primary')} onClick={() => review(forEvent)} disabled={reviewing === forEvent.Id}>
            <Icon name="check" />
            {forEvent.Acknowledged ? t('events.unreview') : t('events.review')}
          </button>
          <Link to="/dashboard/events" className="button button-secondary">
            <Icon name="chevronLeft" className="flip-rtl" />
            {t('footage.backToEvents')}
          </Link>
        </div>
      ) : null}

      <div className="footage-layout">
        <section className="footage-main" aria-label={t('footage.player')} onKeyDown={onStageKey}>
          <div className="video-frame footage-stage" ref={stage}>
            <video ref={player.video} muted={muted} playsInline onClick={player.toggle} aria-label={t('footage.videoOf', { name: camera.Name })} />
            {busy || (!timeline && !remote.error) ? (
              <div className="video-overlay is-light">
                <LoadingState compact />
              </div>
            ) : null}
            {empty || state === 'none' ? (
              <div className="video-overlay" role="status">
                <Icon name="video" size={22} />
                <span>{empty ? t('footage.noVideoDay') : t('footage.noVideoAfter')}</span>
              </div>
            ) : null}
            {state === 'failed' ? (
              <div className="video-overlay" role="alert">
                <Icon name="alert" size={22} />
                <span>{player.error ? describeError(t, player.error) : t('footage.playFailed')}</span>
                <button type="button" className="button button-secondary button-sm" onClick={() => seek(time, { play: true })}>
                  {t('common.retry')}
                </button>
              </div>
            ) : null}
          </div>

          <div className="footage-controls" dir="ltr">
            <div className="transport">
              <button type="button" className="icon-button" onClick={() => toEvent(-1)} disabled={!events.length} aria-label={t('footage.previousEvent')} title={t('footage.previousEvent')}>
                <Icon name="previousEvent" size={18} />
              </button>
              <button type="button" className="icon-button step-button" onClick={() => step(-STEP_MS)} disabled={time === null} aria-label={t('footage.back10')} title={t('footage.back10')}>
                <Icon name="back" size={18} />
              </button>
              <button type="button" className="play-button" onClick={player.toggle} disabled={time === null || !!empty} aria-label={player.playing ? t('footage.pause') : t('footage.play')} title={player.playing ? t('footage.pause') : t('footage.play')}>
                <Icon name={player.playing ? 'pause' : 'play'} size={20} />
              </button>
              <button type="button" className="icon-button step-button" onClick={() => step(STEP_MS)} disabled={time === null} aria-label={t('footage.forward10')} title={t('footage.forward10')}>
                <Icon name="forward" size={18} />
              </button>
              <button type="button" className="icon-button" onClick={() => toEvent(1)} disabled={!events.length} aria-label={t('footage.nextEvent')} title={t('footage.nextEvent')}>
                <Icon name="nextEvent" size={18} />
              </button>
            </div>
            <div className="footage-clock">
              <strong>{time === null ? '' : formatTime(time, locale)}</strong>
              <span className="muted">{formatDate(day.from, locale, { weekday: 'short', day: 'numeric', month: 'short' })}</span>
            </div>
            <div className="footage-tools">
              <QualityPicker value={quality} onChange={setQuality} playing={player.playingQuality} />
              <select className="select-compact" value={player.rate} onChange={(e) => player.setRate(Number(e.target.value))} aria-label={t('footage.speed')} title={t('footage.speed')}>
                {RATES.map((r) => (
                  <option key={r} value={r}>
                    {r + '×'}
                  </option>
                ))}
              </select>
              <button type="button" className="icon-button" onClick={() => setMuted((m) => !m)} aria-label={muted ? t('footage.unmute') : t('footage.mute')} title={muted ? t('footage.unmute') : t('footage.mute')}>
                <Icon name={muted ? 'muted' : 'volume'} size={18} />
              </button>
              <button type="button" className="icon-button" onClick={fullscreen} aria-label={t('footage.fullscreen')} title={t('footage.fullscreen')}>
                <Icon name="expand" size={18} />
              </button>
            </div>
          </div>

          <div className="panel footage-timeline">
            <div className="timeline-tools">
              <button type="button" className={'button button-sm ' + (selection ? 'button-secondary' : 'button-primary')} onClick={() => (selection ? setSelection(null) : select())} disabled={!spans.length}>
                <Icon name="scissors" />
                {selection ? t('footage.cancelSelection') : t('footage.select')}
              </button>
              <div className="timeline-zoom">
                <button type="button" className="icon-button" onClick={() => setView((v) => zoomView(v, day, 2, time === null ? (v.from + v.to) / 2 : time))} disabled={view.to - view.from >= day.to - day.from} aria-label={t('footage.zoomOut')} title={t('footage.zoomOut')}>
                  <Icon name="zoomOut" size={18} />
                </button>
                <button type="button" className="icon-button" onClick={() => setView((v) => zoomView(v, day, 0.5, time === null ? (v.from + v.to) / 2 : time))} aria-label={t('footage.zoomIn')} title={t('footage.zoomIn')}>
                  <Icon name="zoomIn" size={18} />
                </button>
                <button type="button" className="icon-button" onClick={() => setView(day)} disabled={view.to - view.from >= day.to - day.from} aria-label={t('footage.wholeDay')} title={t('footage.wholeDay')}>
                  <Icon name="fit" size={18} />
                </button>
              </div>
            </div>
            <DayTimeline day={day} view={view} onViewChange={setView} spans={spans} events={events} time={time} now={isToday ? Date.now() : day.to} selection={selection} onSeek={(moment) => jump(moment)} onSelect={setSelection} />
            <ul className="timeline-legend">
              <li>
                <span className="legend-swatch legend-video" />
                {t('footage.legendVideo')}
              </li>
              <li>
                <span className="legend-swatch legend-motion" />
                {t('enums.eventType.Motion')}
              </li>
              <li className="timeline-hint">{t('footage.hint')}</li>
            </ul>
          </div>
          {selection ? (
            <RangePanel cameraId={cameraId} dayKey={key} day={day} spans={spans} selection={selection} maxMinutes={maxMinutes} onChange={setSelection} onClose={() => setSelection(null)} onPlay={(moment) => jump(moment, true)} onDelete={() => askDelete(selection)} />
          ) : null}
        </section>

        <section className="panel footage-events" aria-labelledby="day-events">
          <h2 id="day-events" className="panel-title">
            {t('footage.dayEvents')}
          </h2>
          {timeline && !events.length ? <p className="muted">{t('footage.noEvents')}</p> : null}
          <ol>
            {events.map((e) => {
              const current = time !== null && time >= ms(e.StartUtc) - EVENT_LEAD_MS && time <= ms(e.EndUtc || e.StartUtc) + 1000;
              return (
                <li key={e.Id} className={'day-event-row' + (e.Acknowledged ? '' : ' is-unreviewed')}>
                  <button type="button" className={'day-event' + (current ? ' active' : '')} aria-current={current || undefined} onClick={() => jump(ms(e.StartUtc) - EVENT_LEAD_MS, true)}>
                    {e.SnapshotUrl ? <img src={apiClient.mediaUrl(e.SnapshotUrl)} alt="" loading="lazy" /> : <span className="day-event-icon"><Icon name={e.EventType === 'CameraOffline' ? 'alert' : 'activity'} /></span>}
                    <span>
                      <strong>{formatTime(e.StartUtc, locale)}</strong>
                      <span className="muted" dir="auto">{e.Summary || t('enums.eventType.' + e.EventType)}</span>
                    </span>
                  </button>
                  {e.EventType === 'CameraDiscovered' ? null : (
                    <button
                      type="button"
                      className={'icon-button day-event-review' + (e.Acknowledged ? ' is-done' : '')}
                      aria-pressed={!!e.Acknowledged}
                      aria-label={t('footage.reviewEvent', { time: formatTime(e.StartUtc, locale) })}
                      title={e.Acknowledged ? t('events.unreview') : t('events.review')}
                      disabled={reviewing === e.Id}
                      onClick={() => review(e)}
                    >
                      <Icon name="check" />
                    </button>
                  )}
                </li>
              );
            })}
          </ol>
        </section>
      </div>

      <ConfirmModal
        open={!!confirm}
        danger
        title={confirm && confirm.whole ? t('footage.deleteDayTitle') : t('footage.deleteTitle')}
        message={
          confirm
            ? confirm.whole
              ? t('footage.deleteDayMessage', { name: camera.Name, day: formatDate(day.from, locale, { dateStyle: 'full' }) })
              : t('footage.deleteMessage', { name: camera.Name, from: formatTime(confirm.from, locale), to: formatTime(confirm.to, locale), day: formatDate(day.from, locale, { dateStyle: 'full' }) })
            : ''
        }
        detail={<p className="help-text">{confirm && confirm.whole ? t('footage.deleteKeepsClips') : t('footage.deleteEdges', { time: formatLength(segmentMs, locale) })}</p>}
        confirmLabel={t('footage.deleteVideo')}
        error={deleteError}
        onCancel={() => setConfirm(null)}
        onConfirm={remove}
      />
    </div>
  );
}

export default FootageView;
