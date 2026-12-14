import { afterEach, describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import { makeAuth, renderWithProviders } from '../test/render';
import SharedClipView from './SharedClipView';

const KEY = 'abcdefghijklmnopqrstuvwxyz012345';
const CLIP = { Name: 'Delivery', CameraName: 'Front door', StartUtc: '2026-12-11T10:00:00Z', EndUtc: '2026-12-11T10:01:00Z', DurationMs: 60000, SizeBytes: 1000, Status: 'Ready', ExpiresUtc: null, VideoUrl: '/api/v1/shared/' + KEY + '/clip.mp4' };

const answer = (status, body) => vi.fn(async () => new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } }));
const open = () => renderWithProviders(<SharedClipView />, { auth: makeAuth({ isAuthenticated: false }), route: '/share/' + KEY, path: '/share/:key' });

describe('public link', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('plays and downloads the clip without signing in', async () => {
    const fetch = answer(200, CLIP);
    vi.stubGlobal('fetch', fetch);
    open();
    expect(await screen.findByRole('heading', { name: 'Delivery' })).toBeInTheDocument();
    const [url, init] = fetch.mock.calls[0];
    expect(url).toBe('http://localhost:3000/api/v1/shared/' + KEY);
    expect(init.headers.Authorization).toBeUndefined();
    expect(document.querySelector('video').getAttribute('src')).toBe('http://localhost:3000' + CLIP.VideoUrl);
    expect(screen.getByRole('link', { name: 'Download' }).getAttribute('href')).toBe('http://localhost:3000' + CLIP.VideoUrl + '?download=true');
  });

  it('says so when the link no longer works', async () => {
    vi.stubGlobal('fetch', answer(404, { Error: 'NotFound', Message: 'This link is not valid or no longer works.' }));
    open();
    expect(await screen.findByRole('heading', { name: 'This link no longer works' })).toBeInTheDocument();
    expect(document.querySelector('video')).toBeNull();
  });
});
