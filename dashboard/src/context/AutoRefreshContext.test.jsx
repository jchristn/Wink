import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, fireEvent, screen } from '@testing-library/react';
import { renderWithProviders } from '../test/render';
import { AutoRefreshProvider, useAutoRefreshTick } from './AutoRefreshContext';
import PageHeader from '../components/PageHeader';
import { AUTO_REFRESH_SECONDS, pageKeyOf } from '../shared/autoRefresh';

function Page({ onTick, refresh = 0, autoRefresh = true }) {
  useAutoRefreshTick(onTick);
  return <PageHeader title="Cameras" refresh={refresh} autoRefresh={autoRefresh} />;
}

const show = (ui, route = '/dashboard/cameras') => renderWithProviders(<AutoRefreshProvider>{ui}</AutoRefreshProvider>, { route });
const select = () => screen.getByTestId('auto-refresh');

describe('auto-refresh', () => {
  beforeEach(() => {
    localStorage.clear();
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('offers None and 15 to 300 seconds', () => {
    show(<Page onTick={() => {}} />);
    expect([...select().options].map((o) => o.textContent)).toEqual(['None', '15 seconds', '30 seconds', '60 seconds', '120 seconds', '180 seconds', '300 seconds']);
    expect(select().value).toBe('0');
  });

  it('starts at the page rate, refreshes at the chosen one, and stops at None', () => {
    const onTick = vi.fn();
    show(<Page onTick={onTick} refresh={30} />);
    expect(select().value).toBe('30');
    act(() => vi.advanceTimersByTime(30000));
    expect(onTick).toHaveBeenCalledTimes(1);
    fireEvent.change(select(), { target: { value: '15' } });
    act(() => vi.advanceTimersByTime(15000));
    act(() => vi.advanceTimersByTime(15000));
    expect(onTick).toHaveBeenCalledTimes(3);
    fireEvent.change(select(), { target: { value: '0' } });
    act(() => vi.advanceTimersByTime(300000));
    expect(onTick).toHaveBeenCalledTimes(3);
  });

  it('keeps the choice of each page', () => {
    const first = show(<Page onTick={() => {}} refresh={30} />, '/dashboard/cameras/cam_mxmazgjs_Nnf5iqagoOT5t8wS4dE');
    fireEvent.change(select(), { target: { value: '120' } });
    first.unmount();
    show(<Page onTick={() => {}} refresh={30} />, '/dashboard/cameras/cam_mxmazgjs_Axd9VQ3glYfLsMff6iB');
    expect(select().value).toBe('120');
    expect(JSON.parse(localStorage.getItem('wink.autoRefresh'))).toEqual({ 'dashboard/cameras/:id': 120 });
  });

  it('waits for a hidden tab and catches up once when it is shown', () => {
    const onTick = vi.fn();
    show(<Page onTick={onTick} refresh={15} />);
    const hidden = vi.spyOn(document, 'hidden', 'get').mockReturnValue(true);
    act(() => vi.advanceTimersByTime(60000));
    expect(onTick).not.toHaveBeenCalled();
    hidden.mockReturnValue(false);
    act(() => document.dispatchEvent(new Event('visibilitychange')));
    expect(onTick).toHaveBeenCalledTimes(1);
    hidden.mockRestore();
  });

  it('is left out of pages with nothing to load again', () => {
    show(<Page onTick={() => {}} autoRefresh={false} />);
    expect(screen.queryByTestId('auto-refresh')).toBeNull();
  });
});

describe('auto-refresh helpers', () => {
  it('names the page of a path, with ids folded together', () => {
    expect(pageKeyOf('/dashboard/cameras/cam_mxmazgjs_Nnf5iqagoOT5t8wS4dE')).toBe('dashboard/cameras/:id');
    expect(pageKeyOf('/dashboard/events?layout=pictures')).toBe('dashboard/events');
    expect(pageKeyOf('/dashboard/request-history')).toBe('dashboard/request-history');
  });

  it('offers the choices in order, with None first', () => {
    expect(AUTO_REFRESH_SECONDS).toEqual([0, 15, 30, 60, 120, 180, 300]);
  });
});
