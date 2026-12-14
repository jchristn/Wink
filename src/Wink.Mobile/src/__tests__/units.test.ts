import { fitGrid, nextPage } from '@/components/app/LiveWall';
import { daysBack } from '@/components/footage/DayPicker';
import { clipProblem, MAX_CLIP_MS } from '@/components/footage/ClipPanel';
import { barsFor, eventBars, HOUR, ticksBetween } from '@/components/footage/timelineMath';
import { videoFrom } from '@/components/footage/useFootagePlayer';
import i18n from '@/i18n';
import { formatBytes, formatDay, formatLength } from '@/i18n/format';
import { lockTransition } from '@/lib/lockPolicy';
import { clipFileName } from '@/lib/saveClip';
import { roughHours } from '@/screens/ServerScreen';
import { completeUrl } from '@/screens/SignInScreen';
import { cellWidthFor } from '@/components/motion/MotionHeatmap';
import { columnLabel, formatMotionTime, formatScore, heatStyle, isColumnLabelled } from '@/components/motion/motionFormat';
import { columnsFor } from '@/components/motion/RecentMotion';
import { palettes } from '@/theme/palette';
import type { CameraEvent } from '@dashboard/shared/types';

const at = (h: number, m = 0, d = 12) => new Date(2026, 11, d, h, m).getTime();
const range = (from: number, to: number) => ({ StartUtc: new Date(from).toISOString(), EndUtc: new Date(to).toISOString() });
const day = { from: at(0), to: at(24) };

describe('timeline', () => {
  it('puts ticks on round clock times and labels some of them', () => {
    const ticks = ticksBetween(at(1, 10), at(5), 1);
    expect(ticks[0].time).toBe(at(1, 30));
    expect(ticks.filter((x) => x.labelled).map((x) => new Date(x.time).getHours())).toEqual([2, 4]);
  });

  it('draws only what is near the marker, and cuts it at the ends of the day', () => {
    const perMs = 100 / HOUR;
    const bars = barsFor([range(at(22, 0, 11), at(1)), range(at(2), at(3)), range(at(20), at(21))], day, { from: at(0), to: at(6) }, perMs);
    expect(bars.map((b) => [b.left, b.width])).toEqual([[0, 100], [200, 100]]);
  });

  it('keeps short events visible', () => {
    const event = { Id: 'e', EventType: 'Motion', ...range(at(1), at(1) + 1000) } as CameraEvent;
    expect(eventBars([event], day, day, 100 / HOUR, at(2))[0]).toMatchObject({ left: 100, width: 4 });
  });
});

describe('footage', () => {
  it('continues with the next video of the same day only', () => {
    const spans = [range(at(8), at(9)), range(at(11), at(12))];
    expect([videoFrom(spans, at(8, 30)), videoFrom(spans, at(10)), videoFrom(spans, at(13))]).toEqual([at(8, 30), at(11), null]);
    // Going to the day before must not jump back to the day on screen.
    expect(videoFrom(spans, at(10, 0, 11))).toBeNull();
  });

  it('lists the days back to the oldest video', () => {
    expect(daysBack(new Date(at(23, 0, 10)).toISOString(), '2026-12-12')).toEqual(['2026-12-12', '2026-12-11', '2026-12-10']);
    expect(daysBack(null, '2026-12-12')).toEqual(['2026-12-12']);
  });

  it('says why a clip cannot be saved', () => {
    const spans = [range(at(8), at(12))];
    const check = (start: number, end: number) => clipProblem({ start, end }, spans);
    expect(check(at(9), at(9, 5))).toBeNull();
    expect(check(at(9), at(9))).toBe('mobile.clip.tooShort');
    expect(check(at(9), at(9) + MAX_CLIP_MS + 1)).toBe('mobile.clip.tooLong');
    expect(check(at(14), at(14, 5))).toBe('mobile.clip.noVideo');
  });
});

describe('formats', () => {
  it('writes lengths, sizes, and days', () => {
    expect([formatLength(125000), formatLength(3725000), formatLength(0)]).toEqual(['2:05', '1:02:05', '0:00']);
    expect([formatBytes(900, 'en'), formatBytes(1.44e9, 'en'), formatBytes(412e9, 'en')]).toEqual(['900 B', '1.4 GB', '412 GB']);
    expect(['2026-12-12', '2026-12-11', '2026-12-08'].map((d) => formatDay(d, i18n.t, 'en', at(9)))).toEqual(['Today', 'Yesterday', 'Tue, Dec 8']);
  });

  it('makes safe file names for clips', () => {
    expect(clipFileName({ Id: 'clp_1', Name: '../Fox: 10/12?' })).toBe('Fox- 10-12.mp4');
    expect(clipFileName({ Id: 'clp_1', Name: ' / ' })).toBe('clp_1.mp4');
  });

  it('adds the scheme and the port that a person leaves out', () => {
    expect([completeUrl(' 192.168.1.10/ '), completeUrl('192.168.1.10:9000'), completeUrl('https://a.b'), completeUrl('')]).toEqual(['http://192.168.1.10:8801', 'http://192.168.1.10:9000', 'https://a.b', '']);
  });
});

it('locks on a real trip to the background and not for the system sheet', () => {
  expect(lockTransition('inactive', false, false)).toEqual({ lock: false, prompt: false, wentBackground: false });
  expect(lockTransition('background', false, false)).toEqual({ lock: true, prompt: false, wentBackground: true });
  expect(lockTransition('active', true, true)).toEqual({ lock: false, prompt: true, wentBackground: false });
  expect(lockTransition('active', true, false).prompt).toBe(false);
});

describe('camera wall', () => {
  it('keeps rows and columns from 1 to 3, with at most 6 videos', () => {
    expect(fitGrid(2, 1, 'rows')).toEqual({ rows: 2, columns: 1 });
    expect(fitGrid(3, 3, 'rows')).toEqual({ rows: 3, columns: 2 });
    expect(fitGrid(3, 3, 'columns')).toEqual({ rows: 2, columns: 3 });
    expect(fitGrid(0, 9, 'columns')).toEqual({ rows: 1, columns: 3 });
  });

  it('turns to the first page after the last', () => {
    expect([nextPage(0, 3), nextPage(2, 3), nextPage(5, 3), nextPage(0, 1)]).toEqual([1, 0, 0, 0]);
  });
});

it('rounds the time that fits to days or hours', () => {
  expect([roughHours(0.2), roughHours(30), roughHours(100)]).toEqual([1, 30, 96]);
});

describe('motion', () => {
  const t = i18n.getFixedT('en');

  it('says how long the motion lasted in the unit that suits it', () => {
    expect([formatMotionTime(0.4, t, 'en'), formatMotionTime(95, t, 'en'), formatMotionTime(600, t, 'en'), formatMotionTime(9000, t, 'en')]).toEqual(['0 s', '95 s', '10 min', '2.5 h']);
    expect(formatScore(0.734, 'en')).toBe('73%');
    expect(formatScore(7, 'en')).toBe('100%');
  });

  it('labels columns on round clock times, and a week on its midnights', () => {
    expect(isColumnLabelled(new Date(2026, 11, 12, 14, 15), 5, 3)).toBe(true);
    expect(isColumnLabelled(new Date(2026, 11, 12, 14, 10), 5, 3)).toBe(false);
    expect(isColumnLabelled(new Date(2026, 11, 12, 0), 360, 4)).toBe(true);
    expect(isColumnLabelled(new Date(2026, 11, 12, 18), 360, 4)).toBe(false);
    expect(columnLabel(new Date(2026, 11, 12, 0), 'week', 'en')).toBe('Sat');
    expect(columnLabel(new Date(2026, 11, 12, 14, 5), 'hour', 'en')).toMatch(/2:05/);
  });

  it('keeps empty cells apart from low ones in every theme', () => {
    for (const colors of Object.values(palettes)) {
      expect(heatStyle(0, colors)).toMatchObject({ backgroundColor: colors.background, borderColor: colors.border });
      expect(heatStyle(1, colors).backgroundColor).toBe(colors.primary);
      expect(heatStyle(1, colors).opacity).toBeLessThan(heatStyle(4, colors).opacity);
    }
  });

  it('fits an hour on a phone, scrolls a week, and puts cards side by side on wide panes', () => {
    expect(cellWidthFor(390, 12)).toBeGreaterThanOrEqual(18);
    expect((cellWidthFor(390, 12) + 2) * 12).toBeLessThanOrEqual(390 - 104 - 24);
    expect(cellWidthFor(390, 28)).toBe(18);
    expect([columnsFor(390), columnsFor(700), columnsFor(1100)]).toEqual([1, 2, 4]);
  });
});
