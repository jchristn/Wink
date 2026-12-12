import { afterAll, beforeAll, describe, expect, it } from 'vitest';
import { dayRange } from '../shared/localDay';
import { MIN_VIEW_MS, fitRange, fitView, followView, ticks, toFraction, toTime, zoomView } from './timeline';

const HOUR = 3600000;
const before = process.env.TZ;
beforeAll(() => {
  process.env.TZ = 'America/New_York';
});
afterAll(() => {
  if (before === undefined) delete process.env.TZ;
  else process.env.TZ = before;
});

const dayOf = (key) => {
  const { from, to } = dayRange(key);
  return { from: from.getTime(), to: to.getTime() };
};

describe('timeline view', () => {
  it('zooms around the pointer, inside the day, down to the closest zoom', () => {
    const day = dayOf('2026-06-01');
    const around = day.from + 6 * HOUR;
    const closer = zoomView(day, day, 0.5, around);
    expect(closer.to - closer.from).toBe(12 * HOUR);
    expect(toFraction(around, closer)).toBeCloseTo(0.25, 6);
    expect(zoomView(closer, day, 100, around)).toEqual(day);
    const closest = zoomView(day, day, 0.000001, day.to);
    expect(closest).toEqual({ from: day.to - MIN_VIEW_MS, to: day.to });
  });

  it('follows the player out of the view, and stays put otherwise', () => {
    const day = dayOf('2026-06-01');
    const view = fitView(day.from, HOUR, day);
    expect(followView(view, day, day.from + 10)).toBe(view);
    const next = followView(view, day, view.to + 1000);
    expect(next.from).toBeGreaterThan(view.from);
    expect(next.to - next.from).toBe(HOUR);
    expect(toTime(toFraction(next.from + 5, next), next)).toBeCloseTo(next.from + 5, 3);
  });

  it('puts a selection in order and inside the day', () => {
    const day = dayOf('2026-06-01');
    expect(fitRange(day.from + 5000, day.from - 5, day)).toEqual({ from: day.from, to: day.from + 5000 });
    expect(fitRange(day.to, day.to + 9, day)).toEqual({ from: day.to - 1000, to: day.to });
  });
});

describe('timeline labels', () => {
  const hours = (key, count) => ticks(dayOf(key), count).map((t) => new Date(t).getHours());

  it('follow the clock on normal, short, and long days', () => {
    expect(hours('2026-06-01', 12)).toEqual([0, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20, 22, 0]);
    expect(hours('2026-03-08', 12)).toEqual([0, 4, 6, 8, 10, 12, 14, 16, 18, 20, 22, 0]);
    expect(hours('2026-11-01', 24)).toEqual([0, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20, 22, 0]);
    expect(hours('2026-11-01', 25).filter((h) => h === 1)).toHaveLength(2);
  });

  it('get closer together with the zoom', () => {
    const day = dayOf('2026-06-01');
    const view = fitView(day.from + 10 * HOUR, 30 * 60000, day);
    const minutes = ticks(view, 6).map((t) => new Date(t).getMinutes());
    expect(minutes).toEqual([0, 5, 10, 15, 20, 25, 30]);
  });
});
