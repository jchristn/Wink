// The motion area of a camera and how long it keeps video without motion. Both apps edit these.

/** Columns of the motion grid. The server compares pictures of 160 by 90 pixels, so a cell is 10 by 10 pixels. */
export const MOTION_COLUMNS = 16;

/** Rows of the motion grid. */
export const MOTION_ROWS = 9;

/** Cells of the motion grid. */
export const MOTION_CELLS = MOTION_COLUMNS * MOTION_ROWS;

/** Cells as the server stores them: true for a watched cell. Null, empty, or malformed text watches the whole picture. */
export function parseZones(value: string | null | undefined): boolean[] {
  const text = String(value || '');
  if (text.length !== MOTION_CELLS || /[^01]/.test(text)) return new Array<boolean>(MOTION_CELLS).fill(true);
  return text.split('').map((c) => c === '1');
}

/** Text for the server. Null when every cell is watched, which is how the server stores the whole picture. */
export function formatZones(cells: boolean[]): string | null {
  if (cells.length !== MOTION_CELLS) throw new Error('A motion area has ' + MOTION_CELLS + ' cells.');
  if (cells.every(Boolean)) return null;
  return cells.map((c) => (c ? '1' : '0')).join('');
}

/** Number of watched cells. */
export function countZones(cells: boolean[]): number {
  return cells.filter(Boolean).length;
}

/** Index of the cell in a row and column. */
export function zoneIndex(row: number, column: number): number {
  return row * MOTION_COLUMNS + column;
}

/** Cells with the rectangle between two cells set to a value, as a drag over the grid paints it. */
export function paintZones(cells: boolean[], from: number, to: number, value: boolean): boolean[] {
  const top = Math.min(Math.floor(from / MOTION_COLUMNS), Math.floor(to / MOTION_COLUMNS));
  const bottom = Math.max(Math.floor(from / MOTION_COLUMNS), Math.floor(to / MOTION_COLUMNS));
  const left = Math.min(from % MOTION_COLUMNS, to % MOTION_COLUMNS);
  const right = Math.max(from % MOTION_COLUMNS, to % MOTION_COLUMNS);
  return cells.map((c, i) => {
    const row = Math.floor(i / MOTION_COLUMNS);
    const column = i % MOTION_COLUMNS;
    return row >= top && row <= bottom && column >= left && column <= right ? value : c;
  });
}

/** Hours of video without motion that the apps offer to keep. Null keeps everything, 0 keeps only motion. */
export const STILL_RETENTION_CHOICES: (number | null)[] = [null, 0, 6, 12, 24, 48, 72, 168];

/**
 * Choices that make sense for a retention of a number of hours: those shorter than the retention, and the current value
 * when it is not one of them.
 */
export function stillRetentionChoices(retentionHours: number | null | undefined, current: number | null | undefined): (number | null)[] {
  const limit = retentionHours && retentionHours > 0 ? retentionHours : Number.MAX_SAFE_INTEGER;
  const choices = STILL_RETENTION_CHOICES.filter((h) => h === null || h < limit);
  if (current !== null && current !== undefined && !choices.includes(current)) choices.push(current);
  return choices.sort((a, b) => (a === null ? -1 : b === null ? 1 : a - b));
}
