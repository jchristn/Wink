import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, screen } from '@testing-library/react';
import { makeAuth, renderWithProviders } from '../test/render';
import LiveWall from './LiveWall';

const CAMERAS = ['Driveway', 'Front door', 'Side gate'].map((name, i) => ({ Id: 'cam_' + i, Name: name, Status: 'Online', Active: true }));
const names = () => [...document.querySelectorAll('.live-wall-name')].map((e) => e.textContent);

describe('full-screen wall', () => {
  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem('wink.live.wallRows', '1');
    localStorage.setItem('wink.live.wallColumns', '1');
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  const open = (onExit = () => {}) => {
    // The players never get a link, so that the test is about the wall and not about video.
    const apiClient = { startLive: vi.fn(() => new Promise(() => {})), mediaUrl: vi.fn() };
    return renderWithProviders(<LiveWall cameras={CAMERAS} onExit={onExit} />, { auth: makeAuth({ apiClient }) });
  };

  it('shows one page of the chosen rows and columns, and turns the pages by itself when asked', () => {
    open();
    expect(names()).toEqual(['Driveway']);
    act(() => vi.advanceTimersByTime(10000));
    expect(names()).toEqual(['Driveway']);

    fireEvent.change(screen.getByLabelText('Rotate pages'), { target: { value: '5' } });
    act(() => vi.advanceTimersByTime(5000));
    expect(names()).toEqual(['Front door']);
    act(() => vi.advanceTimersByTime(10000));
    expect(names()).toEqual(['Driveway']);
    expect(localStorage.getItem('wink.live.wallRotateSeconds')).toBe('5');

    fireEvent.change(screen.getByLabelText('Rotate pages'), { target: { value: '0' } });
    act(() => vi.advanceTimersByTime(60000));
    expect(names()).toEqual(['Driveway']);
  });

  it('offers the rotation choices and leaves with the exit button', () => {
    const onExit = vi.fn();
    open(onExit);
    const options = [...screen.getByLabelText('Rotate pages').querySelectorAll('option')].map((o) => o.value);
    expect(options).toEqual(['0', '5', '10', '15', '30', '60', '120', '180', '300']);
    fireEvent.click(screen.getByRole('button', { name: /exit full screen/i }));
    expect(onExit).toHaveBeenCalled();
  });
});
