import { describe, expect, it } from 'vitest';
import { NAV_GROUPS, findWorkspace, footagePath } from './routes';

describe('navigation workspaces', () => {
  it('shows few sidebar items', () => {
    expect(NAV_GROUPS.flatMap((g) => g.items).map((i) => i.id)).toEqual(['home', 'live', 'footage', 'cameras', 'settings', 'alerts', 'people', 'advanced']);
  });

  it('keeps every page address, each in one workspace', () => {
    const paths = NAV_GROUPS.flatMap((g) => g.items.flatMap((i) => i.tabs.map((tab) => tab.path)));
    expect(new Set(paths).size).toBe(paths.length);
    expect(paths.length).toBe(19);
  });

  it('finds the workspace and tab of an address', () => {
    expect(findWorkspace('/dashboard/clips')).toMatchObject({ item: { id: 'footage' }, tab: { id: 'clips' } });
    expect(findWorkspace('/dashboard/timeline')).toMatchObject({ item: { id: 'footage' }, tab: { id: 'timeline' } });
    expect(findWorkspace('/dashboard/ai')).toMatchObject({ item: { id: 'settings' }, tab: { id: 'ai' } });
    expect(findWorkspace('/dashboard/cameras/cam_1')).toMatchObject({ item: { id: 'cameras' }, tab: { id: 'cameras' } });
    // Motion moved into Footage: its address only redirects.
    expect(findWorkspace('/dashboard/motion')).toBeNull();
    expect(NAV_GROUPS.find((g) => g.id === 'main').items.find((i) => i.id === 'footage').tabs.map((tab) => tab.id)).toEqual(['timeline', 'events', 'footage', 'clips']);
    expect(findWorkspace('/dashboard/alerts/history')).toMatchObject({ item: { id: 'alerts' }, tab: { id: 'alert-history' } });
    expect(NAV_GROUPS.find((g) => g.id === 'setup').items.find((i) => i.id === 'alerts').tabs.map((tab) => tab.path)).toEqual(['/dashboard/alerts', '/dashboard/alerts/channels', '/dashboard/alerts/history']);
    expect(findWorkspace('/dashboard/nowhere')).toBeNull();
  });
});

describe('footage addresses', () => {
  it('names the camera, and the moment and event when given', () => {
    expect(footagePath('cam_1')).toBe('/dashboard/footage?camera=cam_1');
    expect(footagePath('cam_1', Date.UTC(2026, 11, 14, 8), 'evt_1')).toBe('/dashboard/footage?camera=cam_1&at=2026-12-14T08%3A00%3A00.000Z&event=evt_1');
  });
});
