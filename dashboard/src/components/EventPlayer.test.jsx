import { afterEach, describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import { act, useState } from 'react';
import { makeAuth, renderWithProviders } from '../test/render';
import { ApiError } from '../shared/client';
import EventPlayer from './EventPlayer';

vi.mock('hls.js', () => ({ default: class { static isSupported() { return false; } } }));

const SAVING = 'The video is still being saved. It plays here when it is ready.';
const NONE = 'No video was kept for this event.';
const missing = () => new ApiError({ status: 404, message: 'No video in this range.' });

describe('event video', () => {
  afterEach(() => vi.useRealTimers());

  it('waits for the video of an event that just happened, and asks again until it is saved', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const now = Date.now();
    const event = { Id: 'evt_1', CameraId: 'cam_1', StartUtc: new Date(now - 20000).toISOString(), EndUtc: new Date(now - 16000).toISOString(), SnapshotUrl: null };
    const followPlayback = vi.fn().mockRejectedValueOnce(missing()).mockResolvedValue({ Url: '/vod/1', Spans: [{ StartUtc: new Date(now - 60000).toISOString(), DurationSeconds: 120 }] });
    const apiClient = { followPlayback, mediaUrl: (x) => 'http://127.0.0.1:8800' + (x.Url || x) };
    renderWithProviders(<EventPlayer event={event} label="Video" pictureLabel="Picture" />, { auth: makeAuth({ apiClient }) });
    expect(await screen.findByText(SAVING)).toBeTruthy();
    expect(screen.queryByText(NONE)).toBeNull();
    await act(async () => {
      await vi.advanceTimersByTimeAsync(5000);
    });
    expect(followPlayback).toHaveBeenCalledTimes(2);
    expect(screen.queryByText(SAVING)).toBeNull();
    expect(screen.queryByText(NONE)).toBeNull();
  });

  it('says there is no video for an older event', async () => {
    const event = { Id: 'evt_2', CameraId: 'cam_1', StartUtc: '2026-12-01T03:22:39Z', EndUtc: '2026-12-01T03:22:43Z', SnapshotUrl: null };
    const apiClient = { followPlayback: vi.fn().mockRejectedValue(missing()), mediaUrl: (x) => x };
    renderWithProviders(<EventPlayer event={event} label="Video" pictureLabel="Picture" />, { auth: makeAuth({ apiClient }) });
    expect(await screen.findByText(NONE)).toBeTruthy();
    expect(apiClient.followPlayback).toHaveBeenCalledTimes(1);
  });

  it('plays a growing playlist before the event has ended, and does not start again when it ends', async () => {
    const now = Date.now();
    const event = { Id: 'evt_3', CameraId: 'cam_1', StartUtc: new Date(now - 5000).toISOString(), EndUtc: null, SnapshotUrl: null };
    const followPlayback = vi.fn().mockResolvedValue({ Url: '/vod/3', Growing: true, Spans: [{ StartUtc: new Date(now - 40000).toISOString(), DurationSeconds: 37 }] });
    const apiClient = { followPlayback, mediaUrl: (x) => 'http://127.0.0.1:8800' + (x.Url || x) };
    let finish;
    function Page() {
      const [shown, setShown] = useState(event);
      finish = () => setShown({ ...event, EndUtc: new Date(now).toISOString() });
      return <EventPlayer event={shown} label="Video" pictureLabel="Picture" />;
    }
    renderWithProviders(<Page />, { auth: makeAuth({ apiClient }) });
    await vi.waitFor(() => expect(screen.getByLabelText('Video').getAttribute('src')).toBe('http://127.0.0.1:8800/vod/3'));
    expect(followPlayback.mock.calls[0][1].getTime()).toBe(now - 15000);
    act(() => finish());
    expect(screen.queryByText(SAVING)).toBeNull();
    expect(followPlayback).toHaveBeenCalledTimes(1);
  });
});
