// Just enough PNG handling to make small copies of the brand artwork without an image library: 8-bit RGB and RGBA input,
// RGBA output.
import { deflateSync, inflateSync } from 'node:zlib';

const SIGNATURE = Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);

const CRC_TABLE = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let k = 0; k < 8; k += 1) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});

function crc32(buffer) {
  let c = 0xffffffff;
  for (const byte of buffer) c = CRC_TABLE[(c ^ byte) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

function paeth(a, b, c) {
  const p = a + b - c;
  const [pa, pb, pc] = [Math.abs(p - a), Math.abs(p - b), Math.abs(p - c)];
  return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
}

/** Read a PNG file into { width, height, data } with four bytes per pixel. */
export function decodePng(file) {
  if (!file.subarray(0, 8).equals(SIGNATURE)) throw new Error('Not a PNG file');
  let at = 8;
  let header = null;
  const parts = [];
  while (at < file.length) {
    const length = file.readUInt32BE(at);
    const type = file.toString('latin1', at + 4, at + 8);
    const body = file.subarray(at + 8, at + 8 + length);
    if (type === 'IHDR') header = { width: body.readUInt32BE(0), height: body.readUInt32BE(4), depth: body[8], color: body[9], interlace: body[12] };
    if (type === 'IDAT') parts.push(body);
    at += 12 + length;
  }
  if (!header || header.depth !== 8 || header.interlace || ![2, 6].includes(header.color)) throw new Error('Unsupported PNG format');
  const { width, height } = header;
  const channels = header.color === 6 ? 4 : 3;
  const raw = inflateSync(Buffer.concat(parts));
  const stride = width * channels;
  const rows = Buffer.alloc(stride * height);
  for (let y = 0; y < height; y += 1) {
    const filter = raw[y * (stride + 1)];
    for (let x = 0; x < stride; x += 1) {
      const a = x >= channels ? rows[y * stride + x - channels] : 0;
      const b = y ? rows[(y - 1) * stride + x] : 0;
      const c = y && x >= channels ? rows[(y - 1) * stride + x - channels] : 0;
      const guess = filter === 1 ? a : filter === 2 ? b : filter === 3 ? (a + b) >> 1 : filter === 4 ? paeth(a, b, c) : 0;
      rows[y * stride + x] = (raw[y * (stride + 1) + 1 + x] + guess) & 0xff;
    }
  }
  const data = Buffer.alloc(width * height * 4, 255);
  for (let i = 0; i < width * height; i += 1) rows.copy(data, i * 4, i * channels, i * channels + channels);
  return { width, height, data };
}

/** Write { width, height, data } as a PNG file. */
export function encodePng({ width, height, data }) {
  const stride = width * 4;
  const raw = Buffer.alloc((stride + 1) * height);
  for (let y = 0; y < height; y += 1) {
    raw[y * (stride + 1)] = 4;
    for (let x = 0; x < stride; x += 1) {
      const a = x >= 4 ? data[y * stride + x - 4] : 0;
      const b = y ? data[(y - 1) * stride + x] : 0;
      const c = y && x >= 4 ? data[(y - 1) * stride + x - 4] : 0;
      raw[y * (stride + 1) + 1 + x] = (data[y * stride + x] - paeth(a, b, c)) & 0xff;
    }
  }
  const chunk = (type, body) => {
    const out = Buffer.alloc(12 + body.length);
    out.writeUInt32BE(body.length, 0);
    out.write(type, 4, 'latin1');
    body.copy(out, 8);
    out.writeUInt32BE(crc32(out.subarray(4, 8 + body.length)), 8 + body.length);
    return out;
  };
  const header = Buffer.alloc(13);
  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  header.set([8, 6, 0, 0, 0], 8);
  return Buffer.concat([SIGNATURE, chunk('IHDR', header), chunk('IDAT', deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}

/** Cut away the empty space around the artwork. Pixels fainter than `threshold` count as empty. */
export function trim({ width, height, data }, threshold = 64) {
  let [left, top, right, bottom] = [width, height, -1, -1];
  for (let y = 0; y < height; y += 1) {
    for (let x = 0; x < width; x += 1) {
      if (data[(y * width + x) * 4 + 3] < threshold) continue;
      left = Math.min(left, x);
      right = Math.max(right, x);
      top = Math.min(top, y);
      bottom = Math.max(bottom, y);
    }
  }
  const out = { width: right - left + 1, height: bottom - top + 1 };
  out.data = Buffer.alloc(out.width * out.height * 4);
  for (let y = 0; y < out.height; y += 1) {
    for (let x = 0; x < out.width; x += 1) {
      const from = ((y + top) * width + x + left) * 4;
      if (data[from + 3] >= 16) data.copy(out.data, (y * out.width + x) * 4, from, from + 4);
    }
  }
  return out;
}

/** Scale down to fit a box, keeping proportions. With `square`, center the artwork on a transparent square. */
export function shrink({ width, height, data }, { maxWidth = Infinity, maxHeight = Infinity, square = false }) {
  const scale = Math.min(1, maxWidth / width, maxHeight / height);
  const inner = { width: Math.max(1, Math.round(width * scale)), height: Math.max(1, Math.round(height * scale)) };
  const side = Math.max(inner.width, inner.height);
  const out = { width: square ? side : inner.width, height: square ? side : inner.height };
  const [dx, dy] = [(out.width - inner.width) >> 1, (out.height - inner.height) >> 1];
  out.data = Buffer.alloc(out.width * out.height * 4);
  for (let y = 0; y < inner.height; y += 1) {
    const [y0, y1] = [(y * height) / inner.height, ((y + 1) * height) / inner.height];
    for (let x = 0; x < inner.width; x += 1) {
      const [x0, x1] = [(x * width) / inner.width, ((x + 1) * width) / inner.width];
      // Average the covered area. Colors are weighted by opacity, so empty pixels do not darken the edges.
      const sum = [0, 0, 0, 0];
      let area = 0;
      for (let sy = Math.floor(y0); sy < Math.min(height, Math.ceil(y1)); sy += 1) {
        for (let sx = Math.floor(x0); sx < Math.min(width, Math.ceil(x1)); sx += 1) {
          const weight = (Math.min(y1, sy + 1) - Math.max(y0, sy)) * (Math.min(x1, sx + 1) - Math.max(x0, sx));
          const i = (sy * width + sx) * 4;
          const alpha = data[i + 3] * weight;
          for (let k = 0; k < 3; k += 1) sum[k] += data[i + k] * alpha;
          sum[3] += alpha;
          area += weight;
        }
      }
      const to = ((y + dy) * out.width + x + dx) * 4;
      for (let k = 0; k < 3; k += 1) out.data[to + k] = sum[3] ? Math.round(sum[k] / sum[3]) : 0;
      out.data[to + 3] = Math.round(sum[3] / area);
    }
  }
  return out;
}

/** An .ico file that holds one PNG picture. */
export function encodeIco(image) {
  const png = encodePng(image);
  const head = Buffer.alloc(22);
  head.writeUInt16LE(1, 2);
  head.writeUInt16LE(1, 4);
  head.set([image.width & 0xff, image.height & 0xff], 6);
  head.writeUInt16LE(1, 10);
  head.writeUInt16LE(32, 12);
  head.writeUInt32LE(png.length, 14);
  head.writeUInt32LE(22, 18);
  return Buffer.concat([head, png]);
}
