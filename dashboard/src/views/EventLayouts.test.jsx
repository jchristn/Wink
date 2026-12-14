import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import { useLocation } from 'react-router-dom';
import { makeAuth, renderWithProviders } from '../test/render';
import { heatmapWindow } from '../shared/motion';
import EventsView from './EventsView';
import TimelineView from './TimelineView';
import MotionRedirect from './MotionRedirect';

const CAMERAS = [
  { Id: 'cam_1', Name: 'Driveway', Active: true },
  { Id: 'cam_2', Name: 'Porch', Active: true }
];
const minutesAgo = (n) => new Date(Date.now() - n * 60000).toISOString();
const EVENT = { Id: 'evt_1', CameraId: 'cam_1', EventType: 'Motion', StartUtc: minutesAgo(2), EndUtc: minutesAgo(1.5), Score: 0.12, SnapshotUrl: '/api/v1/media/t1/snapshot.jpg', Acknowledged: false };
const OPEN = { ...EVENT, Id: 'evt_2', CameraId: 'cam_2', StartUtc: minutesAgo(1), EndUtc: null, Score: 0.4, SnapshotUrl: null };

function heatmap(windowId = 'day') {
  const w = heatmapWindow(windowId);
  const buckets = [];
  for (let i = 0; i < 24; i += 1) {
    buckets.push({ BucketStartUtc: new Date(w.fromUtc.getTime() + i * 3600000).toISOString(), BucketEndUtc: new Date(w.fromUtc.getTime() + (i + 1) * 3600000).toISOString() });
  }
  const empty = () => buckets.map(() => ({ Count: 0, MotionSeconds: 0, PeakScore: 0 }));
  const busy = empty();
  busy[23] = { Count: 3, MotionSeconds: 90, PeakScore: 0.5 };
  busy[20] = { Count: 1, MotionSeconds: 5, PeakScore: 0.2 };
  return {
    FromUtc: buckets[0].BucketStartUtc,
    ToUtc: buckets[23].BucketEndUtc,
    BucketMinutes: 60,
    MaxMotionSeconds: 90,
    TotalCount: 4,
    Buckets: buckets,
    Cameras: [
      { CameraId: 'cam_1', CameraName: 'Driveway', TotalCount: 4, TotalMotionSeconds: 95, Cells: busy },
      { CameraId: 'cam_2', CameraName: 'Porch', TotalCount: 0, TotalMotionSeconds: 0, Cells: empty() }
    ]
  };
}

const client = (more = {}) => ({
  listCameras: vi.fn(async () => ({ items: CAMERAS, totalCount: 2 })),
  listMotion: vi.fn(async () => ({ items: [OPEN, EVENT], totalCount: 2, continuationToken: null, endOfResults: true })),
  getEventHeatmap: vi.fn(async () => heatmap()),
  acknowledgeEvent: vi.fn(async (id, value) => ({ ...EVENT, Acknowledged: value })),
  mediaUrl: (link) => 'http://127.0.0.1:8800' + link,
  ...more
});
/** The pages the motion views moved to, by address, so a link from one to the other can be followed. */
function Pages() {
  const { pathname } = useLocation();
  if (pathname.startsWith('/dashboard/motion')) return <MotionRedirect />;
  if (pathname.startsWith('/dashboard/timeline')) return <TimelineView />;
  return <EventsView />;
}
const show = (api, route = '/dashboard/events?layout=pictures') => renderWithProviders(<Pages />, { auth: makeAuth({ apiClient: api }), route });

beforeEach(() => sessionStorage.clear());

describe('events as pictures', () => {
  it('shows motion as cards, newest first, with time, duration, and score', async () => {
    const api = client();
    show(api);
    const cards = await screen.findAllByRole('button', { name: /Driveway|Porch/ });
    expect(cards).toHaveLength(2);
    expect(within(cards[0]).getByText('Porch')).toBeInTheDocument();
    expect(within(cards[0]).getByText('No picture')).toBeInTheDocument();
    expect(within(cards[0]).getByText('Ongoing')).toBeInTheDocument();
    expect(within(cards[1]).getByText('2 minutes ago')).toHaveAttribute('title');
    expect(within(cards[1]).getByText('Score 12%')).toBeInTheDocument();
    expect(within(cards[1]).getByRole('img')).toHaveAttribute('src', 'http://127.0.0.1:8800/api/v1/media/t1/snapshot.jpg');
    const query = api.listMotion.mock.calls[0][0];
    expect(query.cameraId).toBeNull();
    expect(Date.now() - new Date(query.fromUtc).getTime()).toBeGreaterThan(86000000);
  });

  it('filters by camera and range, and opens the event', async () => {
    const api = client();
    show(api);
    await screen.findAllByRole('button', { name: /Driveway/ });
    fireEvent.change(screen.getByLabelText('Camera'), { target: { value: 'cam_2' } });
    await waitFor(() => expect(api.listMotion).toHaveBeenLastCalledWith(expect.objectContaining({ cameraId: 'cam_2' })));
    fireEvent.click(screen.getByRole('button', { name: 'Last Hour' }));
    await waitFor(() => {
      const q = api.listMotion.mock.calls[api.listMotion.mock.calls.length - 1][0];
      expect(Date.now() - new Date(q.fromUtc).getTime()).toBeLessThan(3700000);
    });
    fireEvent.click((await screen.findAllByRole('button', { name: /Driveway/ }))[0]);
    const dialog = await screen.findByRole('dialog');
    expect(within(dialog).getByRole('link', { name: /Watch in Footage/ })).toBeInTheDocument();
  });

  it('loads more with the continuation token', async () => {
    const api = client({
      listMotion: vi.fn(async (q) => (q.continuationToken ? { items: [{ ...EVENT, Id: 'evt_3', StartUtc: minutesAgo(90) }], continuationToken: null, endOfResults: true } : { items: [EVENT], continuationToken: 'next', endOfResults: false }))
    });
    show(api);
    fireEvent.click(await screen.findByRole('button', { name: 'Load more' }));
    await waitFor(() => expect(screen.getAllByRole('button', { name: /Driveway/ })).toHaveLength(2));
    expect(api.listMotion).toHaveBeenLastCalledWith(expect.objectContaining({ continuationToken: 'next' }));
    expect(screen.queryByRole('button', { name: 'Load more' })).not.toBeInTheDocument();
  });

  it('shows that nothing moved', async () => {
    show(client({ listMotion: vi.fn(async () => ({ items: [], endOfResults: true })) }));
    expect(await screen.findByText('No motion')).toBeInTheDocument();
  });

  it('uses the window from the address, and can drop it', async () => {
    const api = client();
    show(api, '/dashboard/events?layout=pictures&camera=cam_1&fromUtc=2026-01-02T03%3A00%3A00.000Z&toUtc=2026-01-02T04%3A00%3A00.000Z');
    await waitFor(() => expect(api.listMotion).toHaveBeenCalledWith(expect.objectContaining({ cameraId: 'cam_1', fromUtc: '2026-01-02T03:00:00.000Z', toUtc: '2026-01-02T04:00:00.000Z' })));
    fireEvent.click(await screen.findByRole('button', { name: 'Show the whole range' }));
    await waitFor(() => expect(api.listMotion).toHaveBeenLastCalledWith(expect.objectContaining({ cameraId: 'cam_1', toUtc: null })));
  });
});

describe('timeline heatmap', () => {
  it('has a row per camera, labelled cells, totals, and a legend', async () => {
    const api = client();
    show(api, '/dashboard/timeline?view=heatmap');
    const table = await screen.findByRole('table');
    expect(within(table).getByRole('rowheader', { name: 'Driveway' })).toBeInTheDocument();
    expect(within(table).getByRole('rowheader', { name: 'Porch' })).toBeInTheDocument();
    const cells = within(table).getAllByRole('button');
    expect(cells).toHaveLength(2);
    expect(cells[1]).toHaveAccessibleName(/^Driveway, .+ to .+: 3 events, 1\.5 minutes of motion$/);
    expect(cells[1].className).toContain('heat-4');
    expect(cells[0].className).toMatch(/heat-[12]/);
    expect(within(table).getAllByText(/Porch, .+: no motion/).length).toBe(24);
    expect(within(table).getByText('Total')).toBeInTheDocument();
    expect(screen.getByText('Seconds of motion')).toBeInTheDocument();
    const query = api.getEventHeatmap.mock.calls[0][0];
    expect(query.bucketMinutes).toBe(60);
    expect(query.toUtc.getMinutes()).toBe(0);
  });

  it('asks for the week in 6 hours', async () => {
    const api = client();
    show(api, '/dashboard/timeline?view=heatmap&range=week');
    await waitFor(() => expect(api.getEventHeatmap).toHaveBeenCalled());
    const query = api.getEventHeatmap.mock.calls[0][0];
    expect(query.bucketMinutes).toBe(360);
    expect(query.toUtc.getHours() % 6).toBe(0);
  });

  it('opens the motion of a cell as pictures in Events', async () => {
    const api = client();
    const data = heatmap();
    show(api, '/dashboard/timeline?view=heatmap');
    const table = await screen.findByRole('table');
    fireEvent.click(within(table).getAllByRole('button')[1]);
    await waitFor(() => expect(api.listMotion).toHaveBeenCalledWith(expect.objectContaining({ cameraId: 'cam_1', fromUtc: data.Buckets[23].BucketStartUtc, toUtc: data.Buckets[23].BucketEndUtc })));
    expect(screen.getByRole('button', { name: 'Pictures' })).toHaveAttribute('aria-pressed', 'true');
  });
});

describe('old motion links', () => {
  it('lead to the heatmap of the timeline, and to the events as pictures', async () => {
    const api = client();
    show(api, '/dashboard/motion?tab=heatmap&range=week');
    await waitFor(() => expect(api.getEventHeatmap).toHaveBeenCalled());
    expect(api.getEventHeatmap.mock.calls[0][0].bucketMinutes).toBe(360);
  });

  it('keep the camera and window of recent motion', async () => {
    const api = client();
    show(api, '/dashboard/motion?camera=cam_2&fromUtc=2026-01-02T03%3A00%3A00.000Z&toUtc=2026-01-02T04%3A00%3A00.000Z');
    await waitFor(() => expect(api.listMotion).toHaveBeenCalledWith(expect.objectContaining({ cameraId: 'cam_2', fromUtc: '2026-01-02T03:00:00.000Z' })));
  });
});

describe('events table', () => {
  it('marks the selected events reviewed at once', async () => {
    const REVIEWED = { ...EVENT, Id: 'evt_9', Acknowledged: true };
    const api = client({ list: vi.fn(async () => ({ items: [EVENT, REVIEWED], totalCount: 2 })) });
    show(api, '/dashboard/events');
    await screen.findAllByText('Driveway');
    fireEvent.click(screen.getByLabelText('Select all rows on this page'));
    fireEvent.click(screen.getByRole('button', { name: 'Mark reviewed' }));
    await waitFor(() => expect(api.acknowledgeEvent).toHaveBeenCalledTimes(1));
    expect(api.acknowledgeEvent).toHaveBeenCalledWith('evt_1', true);
    await waitFor(() => expect(api.list).toHaveBeenCalledTimes(2));
  });
});
