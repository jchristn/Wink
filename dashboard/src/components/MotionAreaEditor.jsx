import { useId, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import Icon from './Icon';
import useSnapshot from '../hooks/useSnapshot';
import { MOTION_CELLS, MOTION_COLUMNS, MOTION_ROWS, countZones, formatZones, paintZones, parseZones, zoneIndex } from '../shared/motionZones';

const ALL = new Array(MOTION_CELLS).fill(true);
const NONE = new Array(MOTION_CELLS).fill(false);

/**
 * The parts of a camera's picture that motion detection ignores: a grid of 16 by 9 cells over a still picture, all watched
 * until the user marks some to ignore. Drag to
 * paint a rectangle in or out; the first cell decides which. With the keyboard, the arrow keys move and Space switches a cell.
 * value is the server's text (null for the whole picture), and onChange receives the new text.
 */
function MotionAreaEditor({ camera, value, onChange, error = null, disabled = false }) {
  const { t } = useTranslation();
  const ids = useId();
  const cells = parseZones(value);
  const [active, setActive] = useState(0);
  const drag = useRef(null);
  const gridRef = useRef(null);
  const online = !!camera?.Id && camera.Active !== false && camera.Status === 'Online';
  const { ref, url } = useSnapshot(camera?.Id, { enabled: online, refreshMs: 300000 });
  const count = countZones(cells);

  const set = (next) => {
    if (!disabled) onChange(formatZones(next));
  };

  const cellAt = (e) => {
    const hit = typeof document.elementFromPoint === 'function' ? document.elementFromPoint(e.clientX, e.clientY) : null;
    const el = (hit && hit.closest ? hit.closest('[data-cell]') : null) || (e.target.closest ? e.target.closest('[data-cell]') : null);
    if (!el || !gridRef.current || !gridRef.current.contains(el)) return null;
    return Number(el.getAttribute('data-cell'));
  };

  const onPointerDown = (e) => {
    if (disabled || (e.pointerType === 'mouse' && e.button !== 0)) return;
    const index = cellAt(e);
    if (index === null) return;
    e.preventDefault();
    drag.current = { from: index, to: index, value: !cells[index], base: cells };
    setActive(index);
    set(paintZones(cells, index, index, !cells[index]));
  };

  const onPointerMove = (e) => {
    const d = drag.current;
    if (!d) return;
    const index = cellAt(e);
    if (index === null || index === d.to) return;
    d.to = index;
    set(paintZones(d.base, d.from, index, d.value));
  };

  const endDrag = () => {
    drag.current = null;
  };

  const move = (index) => {
    setActive(index);
    const el = gridRef.current && gridRef.current.querySelector('[data-cell="' + index + '"]');
    if (el) el.focus();
  };

  const onKeyDown = (e) => {
    const row = Math.floor(active / MOTION_COLUMNS);
    const column = active % MOTION_COLUMNS;
    let next = null;
    switch (e.key) {
      case 'ArrowRight':
        next = zoneIndex(row, Math.min(MOTION_COLUMNS - 1, column + 1));
        break;
      case 'ArrowLeft':
        next = zoneIndex(row, Math.max(0, column - 1));
        break;
      case 'ArrowDown':
        next = zoneIndex(Math.min(MOTION_ROWS - 1, row + 1), column);
        break;
      case 'ArrowUp':
        next = zoneIndex(Math.max(0, row - 1), column);
        break;
      case 'Home':
        next = zoneIndex(e.ctrlKey ? 0 : row, 0);
        break;
      case 'End':
        next = zoneIndex(e.ctrlKey ? MOTION_ROWS - 1 : row, MOTION_COLUMNS - 1);
        break;
      case ' ':
      case 'Enter':
        e.preventDefault();
        set(paintZones(cells, active, active, !cells[active]));
        return;
      default:
        return;
    }
    e.preventDefault();
    move(next);
  };

  const rows = [];
  for (let r = 0; r < MOTION_ROWS; r += 1) {
    const row = [];
    for (let c = 0; c < MOTION_COLUMNS; c += 1) {
      const index = zoneIndex(r, c);
      row.push(
        <div
          key={index}
          role="gridcell"
          data-cell={index}
          tabIndex={index === active ? 0 : -1}
          aria-selected={cells[index]}
          aria-disabled={disabled || undefined}
          aria-label={t('cameras.motionArea.cell', { row: r + 1, column: c + 1 })}
          className={'motion-cell' + (cells[index] ? ' is-watched' : ' is-ignored')}
          onFocus={() => setActive(index)}
        />
      );
    }
    rows.push(
      <div key={r} role="row" className="motion-row">
        {row}
      </div>
    );
  }

  return (
    <div className="motion-area" role="group" aria-labelledby={ids + 'title'} aria-describedby={ids + 'help'}>
      <div className="motion-area-header">
        <span id={ids + 'title'} className="field-label">
          {t('cameras.motionArea.title')}
        </span>
        <span className="motion-area-count muted" aria-live="polite">
          {t('cameras.motionArea.count', { count: MOTION_CELLS - count, total: MOTION_CELLS })}
        </span>
      </div>
      <p id={ids + 'help'} className="help-text">
        {t('cameras.motionArea.help')} {t('cameras.motionArea.keyboard')}
      </p>
      <div className="motion-area-frame" ref={ref} dir="ltr">
        {url ? <img src={url} alt={t('cameras.pictureOf', { name: camera.Name })} /> : <Icon name="video" size={26} />}
        <div
          ref={gridRef}
          role="grid"
          aria-label={t('cameras.motionArea.grid')}
          aria-describedby={ids + 'help'}
          aria-multiselectable="true"
          aria-invalid={!!error || undefined}
          aria-disabled={disabled || undefined}
          className={'motion-grid' + (disabled ? ' is-disabled' : '')}
          onPointerDown={onPointerDown}
          onPointerMove={onPointerMove}
          onPointerUp={endDrag}
          onPointerCancel={endDrag}
          onPointerLeave={endDrag}
          onKeyDown={onKeyDown}
        >
          {rows}
        </div>
      </div>
      {!url ? <p className="help-text">{t('cameras.motionArea.noPicture')}</p> : null}
      <div className="button-row">
        <button type="button" className="button button-secondary button-sm" onClick={() => set(ALL)} disabled={disabled}>
          {t('cameras.motionArea.whole')}
        </button>
        <button type="button" className="button button-secondary button-sm" onClick={() => set(NONE)} disabled={disabled}>
          {t('cameras.motionArea.clear')}
        </button>
      </div>
      {error ? (
        <div className="field-error" role="alert">
          {error}
        </div>
      ) : null}
    </div>
  );
}

export default MotionAreaEditor;
