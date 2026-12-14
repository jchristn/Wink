import { describe, expect, it } from 'vitest';
import { NAV_GROUPS, findWorkspace } from './routes';

describe('navigation workspaces', () => {
  it('shows few sidebar items', () => {
    expect(NAV_GROUPS.flatMap((g) => g.items).map((i) => i.id)).toEqual(['home', 'live', 'footage', 'motion', 'cameras', 'settings', 'people', 'advanced']);
  });

  it('keeps every page address, each in one workspace', () => {
    const paths = NAV_GROUPS.flatMap((g) => g.items.flatMap((i) => i.tabs.map((tab) => tab.path)));
    expect(new Set(paths).size).toBe(paths.length);
    expect(paths.length).toBe(16);
  });

  it('finds the workspace and tab of an address', () => {
    expect(findWorkspace('/dashboard/clips')).toMatchObject({ item: { id: 'footage' }, tab: { id: 'clips' } });
    expect(findWorkspace('/dashboard/ai')).toMatchObject({ item: { id: 'settings' }, tab: { id: 'ai' } });
    expect(findWorkspace('/dashboard/cameras/cam_1')).toMatchObject({ item: { id: 'cameras' }, tab: { id: 'cameras' } });
    expect(findWorkspace('/dashboard/motion')).toMatchObject({ item: { id: 'motion' }, tab: { id: 'motion' } });
    expect(findWorkspace('/dashboard/nowhere')).toBeNull();
  });
});
