import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const S = 256;

let TABLE = null;
function crc32(buf) {
  if (!TABLE) {
    TABLE = new Int32Array(256);
    for (let n = 0; n < 256; n++) {
      let c = n;
      for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
      TABLE[n] = c;
    }
  }
  let c = 0xffffffff;
  for (const b of buf) c = TABLE[(c ^ b) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}

const mix = (a, b, t) => a + (b - a) * t;
const smooth = (d, w) => Math.max(0, Math.min(1, (w - d) / 1.4));

function roundedRect(x, y, cx, cy, hw, hh, r) {
  const dx = Math.abs(x - cx) - (hw - r);
  const dy = Math.abs(y - cy) - (hh - r);
  return Math.hypot(Math.max(dx, 0), Math.max(dy, 0)) + Math.min(Math.max(dx, dy), 0) - r;
}

const px = Buffer.alloc(S * S * 4);
for (let y = 0; y < S; y++) {
  for (let x = 0; x < S; x++) {
    const u = x / S, v = y / S;
    let r = 0, g = 0, b = 0, a = 0;

    const plate = smooth(roundedRect(x, y, 128, 128, 122, 122, 52), 0);
    if (plate > 0) {
      const t = (u + v) / 2;
      r = mix(20, 26, t); g = mix(23, 34, t); b = mix(28, 40, t);
      a = plate;
      const glow = Math.max(0, 1 - Math.hypot(x - 92, y - 84) / 150);
      r += glow * 14; g += glow * 60; b += glow * 52;
    }

    // document sheet outline
    const sheet = roundedRect(x, y, 122, 128, 52, 66, 10);
    const stroke = smooth(Math.abs(sheet) - 5, 0);
    const foldCut = x > 148 && y < 96 && (x - 148) + (96 - y) > 26;
    if (stroke > 0 && !foldCut) {
      r = mix(r, 56, stroke); g = mix(g, 217, stroke); b = mix(b, 192, stroke);
      a = Math.max(a, stroke);
    }
    // folded corner
    const fold = Math.abs((x - 148) + (96 - y) - 26);
    const inFold = x > 146 && y < 98 && x < 176 && y > 62;
    const fs2 = inFold ? smooth(fold - 4, 0) : 0;
    if (fs2 > 0) { r = mix(r, 56, fs2); g = mix(g, 217, fs2); b = mix(b, 192, fs2); a = Math.max(a, fs2); }

    // magnifier
    const ring = Math.abs(Math.hypot(x - 140, y - 150) - 30) - 6;
    const rs = smooth(ring, 0);
    if (rs > 0) { r = mix(r, 110, rs); g = mix(g, 168, rs); b = mix(b, 254, rs); a = Math.max(a, rs); }
    const hx = x - 163, hy = y - 173;
    const along = (hx + hy) / Math.SQRT2;
    const across = Math.abs(hx - hy) / Math.SQRT2;
    const handle = along > 0 && along < 26 ? smooth(across - 5.5, 0) : 0;
    if (handle > 0) { r = mix(r, 110, handle); g = mix(g, 168, handle); b = mix(b, 254, handle); a = Math.max(a, handle); }

    const o = (y * S + x) * 4;
    px[o] = Math.max(0, Math.min(255, Math.round(r)));
    px[o + 1] = Math.max(0, Math.min(255, Math.round(g)));
    px[o + 2] = Math.max(0, Math.min(255, Math.round(b)));
    px[o + 3] = Math.round(a * 255);
  }
}

const raw = Buffer.alloc((S * 4 + 1) * S);
for (let y = 0; y < S; y++) {
  raw[y * (S * 4 + 1)] = 0;
  px.copy(raw, y * (S * 4 + 1) + 1, y * S * 4, (y + 1) * S * 4);
}
const chunk = (type, data) => {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(body));
  return Buffer.concat([len, body, crc]);
};
const ihdr = Buffer.alloc(13);
ihdr.writeUInt32BE(S, 0); ihdr.writeUInt32BE(S, 4);
ihdr[8] = 8; ihdr[9] = 6;
const png = Buffer.concat([
  Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
  chunk('IHDR', ihdr),
  chunk('IDAT', zlib.deflateSync(raw, { level: 9 })),
  chunk('IEND', Buffer.alloc(0)),
]);
fs.writeFileSync(path.join(root, 'public', 'icon.png'), png);
console.log(`[icon] public/icon.png (${png.length} bytes)`);