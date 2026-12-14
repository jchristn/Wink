import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { fireEvent, screen } from '@testing-library/react';
import { makeAuth, renderWithProviders } from '../test/render';
import { ApiError } from '../shared/client';
import { MOTION_CELLS, countZones, parseZones, zoneIndex } from '../shared/motionZones';
import MotionAreaEditor from './MotionAreaEditor';
import StoragePanel from './StoragePanel';

const CAMERA = { Id: 'cam_1', Name: 'Front door', Status: 'Online', Active: true };

function Harness({ initial = null, onValue = () => {}, camera = CAMERA, error = null }) {
  const [value, setValue] = useState(initial);
  return (
    <MotionAreaEditor
      camera={camera}
      value={value}
      error={error}
      onChange={(v) => {
        setValue(v);
        onValue(v);
      }}
    />
  );
}

const apiClient = (more = {}) => ({ getSnapshot: vi.fn(async () => Promise.reject(new ApiError({ status: 404 }))), ...more });
const show = (ui, client = apiClient()) => renderWithProviders(ui, { auth: makeAuth({ apiClient: client }) });
const cell = (row, column) => screen.getByRole('gridcell', { name: 'Row ' + (row + 1) + ', column ' + (column + 1) });

describe('motion area editor', () => {
  it('paints a rectangle out of the picture by dragging, and back in from an ignored cell', () => {
    const onValue = vi.fn();
    show(<Harness onValue={onValue} />);
    expect(screen.getByText('Ignored: 0 of 144 parts')).toBeInTheDocument();
    fireEvent.pointerDown(cell(0, 0), { button: 0, pointerType: 'mouse' });
    fireEvent.pointerMove(cell(2, 3), { pointerType: 'mouse' });
    fireEvent.pointerUp(cell(2, 3));
    const cells = parseZones(onValue.mock.calls.at(-1)[0]);
    expect(countZones(cells)).toBe(MOTION_CELLS - 12);
    expect(cells[zoneIndex(2, 3)]).toBe(false);
    expect(cell(1, 1)).toHaveAttribute('aria-selected', 'false');
    expect(screen.getByText('Ignored: 12 of 144 parts')).toBeInTheDocument();

    fireEvent.pointerDown(cell(1, 1), { button: 0, pointerType: 'mouse' });
    fireEvent.pointerUp(cell(1, 1));
    expect(cell(1, 1)).toHaveAttribute('aria-selected', 'true');
    // Moving without a button pressed paints nothing.
    fireEvent.pointerMove(cell(0, 0), { pointerType: 'mouse' });
    expect(cell(0, 0)).toHaveAttribute('aria-selected', 'false');
  });

  it('moves with the arrow keys and switches a cell with Space or Enter', () => {
    const onValue = vi.fn();
    show(<Harness onValue={onValue} />);
    const first = cell(0, 0);
    expect(first).toHaveAttribute('tabindex', '0');
    first.focus();
    fireEvent.keyDown(first, { key: 'ArrowRight' });
    fireEvent.keyDown(document.activeElement, { key: 'ArrowDown' });
    expect(document.activeElement).toBe(cell(1, 1));
    expect(cell(1, 1)).toHaveAttribute('tabindex', '0');
    expect(first).toHaveAttribute('tabindex', '-1');
    fireEvent.keyDown(document.activeElement, { key: ' ' });
    expect(cell(1, 1)).toHaveAttribute('aria-selected', 'false');
    fireEvent.keyDown(document.activeElement, { key: 'Enter' });
    expect(cell(1, 1)).toHaveAttribute('aria-selected', 'true');
    expect(onValue.mock.calls.at(-1)[0]).toBeNull();
    fireEvent.keyDown(document.activeElement, { key: 'ArrowLeft' });
    fireEvent.keyDown(document.activeElement, { key: 'ArrowLeft' });
    expect(document.activeElement).toBe(cell(1, 0));
  });

  it('clears the area and takes the whole picture again', () => {
    const onValue = vi.fn();
    show(<Harness onValue={onValue} />);
    fireEvent.click(screen.getByRole('button', { name: 'Ignore everything' }));
    expect(onValue).toHaveBeenLastCalledWith('0'.repeat(MOTION_CELLS));
    expect(screen.getByText('Ignored: 144 of 144 parts')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Watch everything' }));
    expect(onValue).toHaveBeenLastCalledWith(null);
  });

  it('shows the picture of an online camera, and a note without one', async () => {
    const getSnapshot = vi.fn(async () => new Blob(['x'], { type: 'image/jpeg' }));
    URL.createObjectURL = vi.fn(() => 'blob:picture');
    URL.revokeObjectURL = vi.fn();
    const first = show(<Harness />, apiClient({ getSnapshot }));
    expect(await screen.findByAltText('Latest picture from Front door')).toHaveAttribute('src', 'blob:picture');
    first.unmount();
    show(<Harness camera={{ Name: '' }} error="Leave at least one part of the picture watched." />);
    expect(screen.getByText(/No picture from the camera right now/)).toBeInTheDocument();
    expect(screen.getByRole('alert')).toHaveTextContent('Leave at least one part');
    expect(screen.getByRole('grid', { name: 'Parts of the picture' })).toHaveAttribute('aria-invalid', 'true');
  });
});

describe('storage estimate', () => {
  const overview = { RecordingBytes: 1e9, ClipBytes: 0, ClipsTotal: 0, FreeBytes: 10e9, RecordingBytesPerHour: 1e9, RecordingRetentionHours: 168, RecordingBytesNeeded: 60e9, RecordingBytesAvailable: 6e9 };

  it('says how long the space lasts from the hours the server counted', async () => {
    show(<StoragePanel overview={{ ...overview, RecordingHoursAvailable: 72 }} />);
    expect(await screen.findByText(/Room for only about 3 days of video/)).toBeInTheDocument();
  });

  it('falls back to the rate when the server does not count the hours', () => {
    show(<StoragePanel overview={overview} />);
    expect(screen.getByText(/Room for only about 6 hours of video/)).toBeInTheDocument();
  });
});
