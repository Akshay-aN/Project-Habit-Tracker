// Generates the PNG app icons (green tile + white tick) with no dependencies.
// Run with: npm run icons   (Node 23.6+ runs .ts files directly)
import zlib from 'node:zlib';
import fs from 'node:fs';

type Point = [number, number];

const CRC = new Uint32Array(256).map((_, n) => {
  let c = n;
  for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});
const crc32 = (buf: Buffer): number => {
  let c = 0xffffffff;
  for (const b of buf) c = CRC[(c ^ b) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
};
const chunk = (type: string, data: Buffer): Buffer => {
  const len = Buffer.alloc(4);
  len.writeUInt32BE(data.length);
  const td = Buffer.concat([Buffer.from(type), data]);
  const crc = Buffer.alloc(4);
  crc.writeUInt32BE(crc32(td));
  return Buffer.concat([len, td, crc]);
};

function distToSeg(px: number, py: number, [ax, ay]: Point, [bx, by]: Point): number {
  const dx = bx - ax;
  const dy = by - ay;
  const t = Math.max(0, Math.min(1, ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy)));
  return Math.hypot(px - (ax + t * dx), py - (ay + t * dy));
}

// Full-bleed green square with a white tick; iOS/Android apply their own rounded mask.
function icon(size: number): Buffer {
  const raw = Buffer.alloc((size * 4 + 1) * size);
  const pts: Point[] = [
    [0.28, 0.52],
    [0.44, 0.68],
    [0.74, 0.36],
  ];
  const half = 0.045;
  const S = 4;
  for (let y = 0; y < size; y++) {
    raw[y * (size * 4 + 1)] = 0;
    for (let x = 0; x < size; x++) {
      let tick = 0;
      for (let sy = 0; sy < S; sy++) {
        for (let sx = 0; sx < S; sx++) {
          const u = (x + (sx + 0.5) / S) / size;
          const v = (y + (sy + 0.5) / S) / size;
          if (Math.min(distToSeg(u, v, pts[0], pts[1]), distToSeg(u, v, pts[1], pts[2])) <= half) tick++;
        }
      }
      const w = tick / (S * S);
      const o = y * (size * 4 + 1) + 1 + x * 4;
      raw[o] = Math.round(0x15 + (255 - 0x15) * w);
      raw[o + 1] = Math.round(0x80 + (255 - 0x80) * w);
      raw[o + 2] = Math.round(0x3d + (255 - 0x3d) * w);
      raw[o + 3] = 255;
    }
  }
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(size, 0);
  ihdr.writeUInt32BE(size, 4);
  ihdr[8] = 8;
  ihdr[9] = 6;
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk('IHDR', ihdr),
    chunk('IDAT', zlib.deflateSync(raw)),
    chunk('IEND', Buffer.alloc(0)),
  ]);
}

fs.writeFileSync(new URL('../public/icon-192.png', import.meta.url), icon(192));
fs.writeFileSync(new URL('../public/icon-512.png', import.meta.url), icon(512));
console.log('icons written');
