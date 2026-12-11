// Texturas "pintadas", sem emenda, geradas por código e salvas em PNG.
import { writeFile, mkdir } from 'node:fs/promises';
import { deflateSync, crc32 } from 'node:zlib';
import { makeRandom } from './lib/mesh-builder.js';

const SIZE = 1024;

function png(pixels) {
  const chunk = (type, data) => {
    const length = Buffer.alloc(4), crc = Buffer.alloc(4);
    length.writeUInt32BE(data.length);
    const body = Buffer.concat([Buffer.from(type), data]);
    crc.writeUInt32BE(crc32(body) >>> 0);
    return Buffer.concat([length, body, crc]);
  };
  const header = Buffer.alloc(13);
  header.writeUInt32BE(SIZE, 0);
  header.writeUInt32BE(SIZE, 4);
  header.set([8, 0, 0, 0, 0], 8); // 8 bits, tons de cinza
  const raw = Buffer.alloc((SIZE + 1) * SIZE);
  for (let y = 0; y < SIZE; y++) for (let x = 0; x < SIZE; x++) raw[y * (SIZE + 1) + 1 + x] = pixels[y * SIZE + x];
  return Buffer.concat([
    Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]),
    chunk('IHDR', header), chunk('IDAT', deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0)),
  ]);
}

function noise(seed, cells) {
  const random = makeRandom(seed);
  const grid = Array.from({ length: cells * cells }, () => random());
  const at = (x, y) => grid[((y % cells + cells) % cells) * cells + ((x % cells + cells) % cells)];
  return (u, v) => {
    const x = u * cells, y = v * cells, ix = Math.floor(x), iy = Math.floor(y);
    const fx = (x - ix) ** 2 * (3 - 2 * (x - ix)), fy = (y - iy) ** 2 * (3 - 2 * (y - iy));
    const top = at(ix, iy) + (at(ix + 1, iy) - at(ix, iy)) * fx;
    const bottom = at(ix, iy + 1) + (at(ix + 1, iy + 1) - at(ix, iy + 1)) * fx;
    return top + (bottom - top) * fy;
  };
}

/** Pedras irregulares (Voronoi) com contorno escuro, quina iluminada e pinceladas. */
function stones({ seed, cells, stretch, gap, bevel }) {
  const random = makeRandom(seed);
  const points = Array.from({ length: cells * cells }, (_, i) => ({
    x: ((i % cells) + 0.15 + random() * 0.7) / cells,
    y: (Math.floor(i / cells) + 0.15 + random() * 0.7) / cells,
    shade: 0.62 + random() * 0.34,
    tilt: random() - 0.5,
  }));
  const warpX = noise(seed + 1, 12), warpY = noise(seed + 2, 12), brush = noise(seed + 3, 48), blot = noise(seed + 4, 9);
  const grain = noise(seed + 5, 256), crackA = noise(seed + 6, 14), crackB = noise(seed + 7, 34), where = noise(seed + 8, 7);
  const soft = (a, b, x) => { const k = Math.max(0, Math.min(1, (x - a) / (b - a))); return k * k * (3 - 2 * k); };
  const pixels = new Uint8Array(SIZE * SIZE);
  for (let py = 0; py < SIZE; py++) {
    for (let px = 0; px < SIZE; px++) {
      const u = px / SIZE, v = py / SIZE;
      const x = u + (warpX(u, v) - 0.5) * 0.06, y = v + (warpY(u, v) - 0.5) * 0.06;
      let best = 9, second = 9, owner, dx = 0, dy = 0;
      for (const p of points) {
        let ex = x - p.x, ey = y - p.y;
        ex -= Math.round(ex); ey -= Math.round(ey);
        const d = Math.hypot(ex, ey * stretch);
        if (d < best) { second = best; best = d; owner = p; dx = ex; dy = ey; }
        else if (d < second) second = d;
      }
      const edge = (second - best) * cells;
      let value = owner.shade + (dx * owner.tilt - dy) * cells * bevel;
      value += (brush(u * 1, v * 3) - 0.5) * 0.22 + (blot(u, v) - 0.5) * 0.2;
      // Poros e salpicos.
      const g = grain(u, v);
      value += (g - 0.5) * 0.1;
      if (g > 0.83) value -= (g - 0.83) * 1.1;
      // Trincas finas, só em algumas pedras.
      const crack = Math.abs(crackA(u, v) - crackB(u, v));
      value -= (1 - soft(0.008, 0.03, crack)) * soft(0.52, 0.68, where(u, v)) * 0.3;
      // Quina clara em cima, sombra embaixo e junta com transição suave.
      const rim = 1 - soft(gap * 1.4, gap * 2.6, edge);
      value += rim * (dy < 0 ? 0.18 : -0.08);
      const joint = 1 - soft(gap * 0.75, gap * 1.3, edge);
      value += (0.16 + brush(u, v) * 0.1 - value) * joint;
      pixels[py * SIZE + px] = Math.max(0, Math.min(255, Math.round(value * 255)));
    }
  }
  return png(pixels);
}

export async function buildTextures(folder) {
  await mkdir(folder, { recursive: true });
  await writeFile(`${folder}stone.png`, stones({ seed: 21, cells: 5, stretch: 1.5, gap: 0.09, bevel: 0.28 }));
  await writeFile(`${folder}ground.png`, stones({ seed: 57, cells: 9, stretch: 1, gap: 0.12, bevel: 0.2 }));
}
