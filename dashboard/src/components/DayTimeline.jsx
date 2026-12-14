import { useEffect, useMemo, useRef, useState } from 'react';
import { useLocale } from '../i18n';
import { formatDateTime, formatTime } from '../i18n/formatters';
import useElementWidth from '../hooks/useElementWidth';
import { clamp, fitRange, fitView, ticks, toFraction, toTime, zoomView } from '../utils/timeline';

const SECOND = 1000;
const LABEL_PX = 76;
// A press that moves this far is a drag that selects, not a click.
const DRAG_PX = 5;
// A press this close to the moment being played moves it.
const CURSOR_PX = 8;
const TONES = { Motion: 'motion', CameraOffline: 'offline', CameraOnline: 'online', CameraDiscovered: 'online' };

/** A handle at one end of the selection. */
function Handle({ side, value, day, label, text, style, onChange, onDrag }) {
  const onKeyDown = (e) => {
    const step = { ArrowLeft: -1, ArrowDown: -1, ArrowRight: 1, ArrowUp: 1, PageDown: -60, PageUp: 60 }[e.key];
    if (!step) return;
    e.preventDefault();
    e.stopPropagation();
    onChange(value + step * (e.shiftKey ? 10 : 1) * SECOND);
  };
  return (
    <div
      className={'timeline-handle handle-' + side}
      style={style}
      role="slider"
      tabIndex={0}
      aria-label={label}
      aria-valuemin={day.from}
      aria-valuemax={day.to}
      aria-valuenow={Math.round(value)}
      aria-valuetext={text}
      onKeyDown={onKeyDown}
      onPointerDown={(e) => {
        e.preventDefault();
        e.stopPropagation();
        e.currentTarget.focus();
        e.currentTarget.setPointerCapture(e.pointerId);
      }}
      onPointerMove={(e) => e.currentTarget.hasPointerCapture(e.pointerId) && onDrag(e.clientX)}
    />
  );
}

/**
 * A day of one camera: where there is video, motion above it, and the moment being played. Click or use the arrow keys to
 * go to another moment, drag the moment being played to move it, and drag anywhere else to select a part of the day. Time
 * runs left to right in every language, like the video controls.
 *
 * `day` and `view` are { from, to } in milliseconds. `selection` is the same, or null.
 */
function DayTimeline({ day, view, onViewChange, spans, events, time, now, selection, onSeek, onSelect }) {
  const { t, locale } = useLocale();
  const [track, width] = useElementWidth();
  const [drag, setDrag] = useState(null);
  const [hover, setHover] = useState(null);
  const press = useRef(null);
  const state = useRef({});
  state.current = { view, day, onViewChange };

  const at = (clientX) => {
    const box = track.current.getBoundingClientRect();
    return toTime((clientX - box.left) / box.width, view);
  };
  const left = (moment) => toFraction(moment, view) * 100 + '%';
  const block = (from, to) => ({ left: left(Math.max(from, view.from)), width: Math.max(0, toFraction(Math.min(to, view.to), view) - toFraction(Math.max(from, view.from), view)) * 100 + '%' });
  const inView = (from, to) => to >= view.from && from <= view.to;
  const clock = (moment) => formatTime(moment, locale, { timeStyle: 'medium' });

  // Pinch or Ctrl and the wheel zoom. A sideways wheel moves. React listens passively, so this is added by hand.
  useEffect(() => {
    const element = track.current;
    if (!element) return undefined;
    const onWheel = (e) => {
      const { view: v, day: d, onViewChange: change } = state.current;
      const box = element.getBoundingClientRect();
      if (e.ctrlKey || e.metaKey) {
        e.preventDefault();
        change(zoomView(v, d, Math.exp(clamp(e.deltaY, -50, 50) / 100), toTime((e.clientX - box.left) / box.width, v)));
      } else if (Math.abs(e.deltaX) > Math.abs(e.deltaY)) {
        e.preventDefault();
        change(fitView(v.from + (e.deltaX / box.width) * (v.to - v.from), v.to - v.from, d));
      }
    };
    element.addEventListener('wheel', onWheel, { passive: false });
    return () => element.removeEventListener('wheel', onWheel);
  }, [track]);

  const marks = useMemo(() => ticks(view, width / LABEL_PX), [view, width]);
  const step = marks.length > 1 ? marks[1] - marks[0] : 3600000;
  const shownTime = drag === null ? time : drag;

  const onKeyDown = (e) => {
    const from = time === null ? day.from : time;
    const keys = {
      ArrowLeft: from - (e.shiftKey ? 60 : 10) * SECOND,
      ArrowRight: from + (e.shiftKey ? 60 : 10) * SECOND,
      PageDown: from - 3600 * SECOND,
      PageUp: from + 3600 * SECOND,
      Home: day.from,
      End: spans.length ? new Date(spans[spans.length - 1].EndUtc).getTime() - 10 * SECOND : day.from
    };
    if (e.key in keys) {
      e.preventDefault();
      onSeek(clamp(keys[e.key], day.from, day.to - SECOND));
    } else if (e.key === '+' || e.key === '=') onViewChange(zoomView(view, day, 0.5, from));
    else if (e.key === '-') onViewChange(zoomView(view, day, 2, from));
  };

  const size = view.to - view.from;
  const zoomed = size < day.to - day.from;

  return (
    <div className="timeline" dir="ltr">
      <div className="timeline-area">
        <div
          ref={track}
          className="timeline-track"
          role="slider"
          tabIndex={0}
          aria-label={t('footage.timeline')}
          aria-valuemin={day.from}
          aria-valuemax={day.to}
          aria-valuenow={Math.round(time === null ? day.from : time)}
          aria-valuetext={time === null ? t('common.none') : clock(time)}
          onKeyDown={onKeyDown}
          onPointerDown={(e) => {
            if (e.button !== 0) return;
            e.currentTarget.setPointerCapture(e.pointerId);
            const moment = at(e.clientX);
            // Pressing on the moment being played moves it. Anywhere else, a click goes there and a drag selects.
            const box = track.current.getBoundingClientRect();
            const onCursor = time !== null && Math.abs(e.clientX - (box.left + toFraction(time, view) * box.width)) <= CURSOR_PX;
            press.current = { x: e.clientX, time: moment, mode: onCursor ? 'scrub' : 'click' };
            if (onCursor) setDrag(moment);
          }}
          onPointerMove={(e) => {
            const p = press.current;
            if (!p) {
              if (e.pointerType === 'mouse') setHover(at(e.clientX));
              return;
            }
            if (p.mode === 'scrub') {
              setDrag(at(e.clientX));
              return;
            }
            if (p.mode === 'click' && Math.abs(e.clientX - p.x) < DRAG_PX) return;
            p.mode = 'select';
            const moment = at(e.clientX);
            const from = Math.min(p.time, moment);
            setHover(moment);
            onSelect(fitRange(from, Math.max(p.time, moment, from + SECOND), day));
          }}
          onPointerUp={() => {
            const p = press.current;
            press.current = null;
            if (p && p.mode === 'scrub' && drag !== null) onSeek(drag);
            else if (p && p.mode === 'click') onSeek(p.time);
            setDrag(null);
          }}
          onPointerCancel={() => {
            press.current = null;
            setDrag(null);
          }}
          onPointerLeave={() => setHover(null)}
        >
          <div className="timeline-events">
            {events
              .filter((e) => inView(new Date(e.StartUtc).getTime(), new Date(e.EndUtc || e.StartUtc).getTime()))
              .map((e) => (
                <span key={e.Id} className={'timeline-event event-' + (TONES[e.EventType] || 'online')} style={block(new Date(e.StartUtc).getTime(), new Date(e.EndUtc || e.StartUtc).getTime())} />
              ))}
          </div>
          <div className="timeline-video">
            {spans
              .map((s) => [new Date(s.StartUtc).getTime(), new Date(s.EndUtc).getTime()])
              .filter(([from, to]) => inView(from, to))
              .map(([from, to]) => (
                <span key={from} className="timeline-span" style={block(from, to)} />
              ))}
            {now < view.to ? <span className="timeline-future" style={block(Math.max(now, view.from), view.to)} /> : null}
          </div>
          {selection && inView(selection.from, selection.to) ? <span className="timeline-selection" style={block(selection.from, selection.to)} /> : null}
          {hover !== null && drag === null ? (
            <span className="timeline-hover" style={{ left: left(hover) }}>
              <span>{clock(hover)}</span>
            </span>
          ) : null}
          {shownTime !== null && shownTime >= view.from && shownTime <= view.to ? (
            <span className={'timeline-cursor' + (drag !== null ? ' dragging' : '')} style={{ left: left(shownTime) }}>
              {drag !== null ? <span>{clock(drag)}</span> : null}
            </span>
          ) : null}
        </div>
        {selection
          ? ['from', 'to'].map((side) =>
              selection[side] >= view.from && selection[side] <= view.to ? (
                <Handle
                  key={side}
                  side={side}
                  day={day}
                  value={selection[side]}
                  label={side === 'from' ? t('footage.selectionStart') : t('footage.selectionEnd')}
                  text={clock(selection[side])}
                  style={{ left: left(selection[side]) }}
                  onChange={(value) => onSelect(side === 'from' ? fitRange(Math.min(value, selection.to - SECOND), selection.to, day) : fitRange(selection.from, Math.max(value, selection.from + SECOND), day))}
                  onDrag={(x) => onSelect(side === 'from' ? fitRange(Math.min(at(x), selection.to - SECOND), selection.to, day) : fitRange(selection.from, Math.max(at(x), selection.from + SECOND), day))}
                />
              ) : null
            )
          : null}
        <div className="timeline-axis" aria-hidden="true">
          {marks.map((m) => (
            <span key={m} style={{ left: left(m) }} className={m - view.from < size * 0.02 ? 'is-first' : view.to - m < size * 0.02 ? 'is-last' : ''}>
              {formatDateTime(m, locale, step >= 3600000 ? { hour: 'numeric' } : { hour: 'numeric', minute: '2-digit' })}
            </span>
          ))}
        </div>
      </div>
      {zoomed ? (
        <input
          type="range"
          className="timeline-scroll"
          style={{ '--thumb': Math.max(6, (size / (day.to - day.from)) * 100) + '%' }}
          min={day.from}
          max={day.to - size}
          step={SECOND}
          value={view.from}
          onChange={(e) => onViewChange(fitView(Number(e.target.value), size, day))}
          aria-label={t('footage.scroll')}
          aria-valuetext={clock(view.from)}
        />
      ) : null}
    </div>
  );
}

export default DayTimeline;
