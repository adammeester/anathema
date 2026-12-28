// Draws shapes as worked metal: a silhouette (SVG) becomes a height map by its distance to the edge, which is lit from the
// upper left with an ember glow from below, and weathered. Everything in the menu art goes through this, so it all sits
// under the same light. Colours are plain sRGB from 0 to 1; a canvas is measured in the units it is drawn at on a 1080
// high screen, and holds `scale` pixels for each.
import { Resvg } from "@resvg/resvg-js";
import { writeFileSync, mkdirSync } from "node:fs";
import { deflateSync, crc32 } from "node:zlib";
import { dirname } from "node:path";

// --- Numbers ---------------------------------------------------------------------------------------------------------------

export const clamp = (v, a = 0, b = 1) => v < a ? a : v > b ? b : v;
export const mix = (a, b, t) => a + (b - a) * t;
export const smooth = (a, b, v) => { const t = clamp((v - a) / (b - a)); return t * t * (3 - 2 * t); };
export const rgb = hex => [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255);

export function random(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const lattice = new Float32Array(65536);
{ const r = random(40000); for (let i = 0; i < lattice.length; i++) lattice[i] = r(); }
function value(x, y) {
  const xi = Math.floor(x), yi = Math.floor(y), fx = x - xi, fy = y - yi;
  const u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
  const at = (i, j) => lattice[((j & 255) << 8) | (i & 255)];
  return mix(mix(at(xi, yi), at(xi + 1, yi), u), mix(at(xi, yi + 1), at(xi + 1, yi + 1), u), v);
}
// 0 to 1, around 0.5.
export function fbm(x, y, octaves = 4) {
  let sum = 0, amp = 0.5, total = 0;
  for (let o = 0; o < octaves; o++) { sum += value(x + o * 37.7, y + o * 91.3) * amp; total += amp; amp *= 0.5; x *= 2; y *= 2; }
  return sum / total;
}

// --- Fields -------------------------------------------------------------------------------------------------------------------

// Exact distance, in pixels, from every pixel inside the mask to the nearest one outside it (Felzenszwalb and Huttenlocher).
function distance(inside, w, h) {
  const INF = 1e12, f = new Float64Array(w * h);
  for (let i = 0; i < f.length; i++) f[i] = inside[i] ? INF : 0;
  const n = Math.max(w, h), g = new Float64Array(n), v = new Int32Array(n), z = new Float64Array(n + 1);
  const pass = (count, stride, start) => {
    for (let q = 0; q < count; q++) g[q] = f[start + q * stride];
    let k = 0; v[0] = 0; z[0] = -INF; z[1] = INF;
    for (let q = 1; q < count; q++) {
      let s;
      do { const p = v[k]; s = ((g[q] + q * q) - (g[p] + p * p)) / (2 * q - 2 * p); } while (s <= z[k] && --k >= 0);
      k++; v[k] = q; z[k] = s; z[k + 1] = INF;
    }
    k = 0;
    for (let q = 0; q < count; q++) { while (z[k + 1] < q) k++; const d = q - v[k]; f[start + q * stride] = d * d + g[v[k]]; }
  };
  for (let x = 0; x < w; x++) pass(h, w, x);
  for (let y = 0; y < h; y++) pass(w, 1, y * w);
  const out = new Float32Array(w * h);
  for (let i = 0; i < out.length; i++) out[i] = Math.min(Math.sqrt(f[i]), 1e5);
  return out;
}

export function blur(src, w, h, radius) {
  if (radius < 0.5) return src;
  let a = src, b = new Float32Array(src.length);
  const r = Math.max(1, Math.round(radius * 0.58)); // three box passes make a good enough bell
  for (let i = 0; i < 3; i++) {
    const c = new Float32Array(src.length), k = 1 / (2 * r + 1);
    for (let y = 0; y < h; y++) {
      let s = 0; const o = y * w;
      for (let x = -r; x <= r; x++) s += a[o + clamp(x, 0, w - 1)];
      for (let x = 0; x < w; x++) { b[o + x] = s * k; s += a[o + Math.min(w - 1, x + r + 1)] - a[o + Math.max(0, x - r)]; }
    }
    for (let x = 0; x < w; x++) {
      let s = 0;
      for (let y = -r; y <= r; y++) s += b[clamp(y, 0, h - 1) * w + x];
      for (let y = 0; y < h; y++) { c[y * w + x] = s * k; s += b[Math.min(h - 1, y + r + 1) * w + x] - b[Math.max(0, y - r) * w + x]; }
    }
    a = c;
  }
  return a;
}

// --- Materials: dark, middle and light tone, how hard they shine, and how worn they are ------------------------------------------

export const METAL = {
  iron: { tones: ["#0b0a0a", "#46423e", "#b3aa9c"], shine: 0.35, gloss: 14, wear: 0.42, pits: 0.5 },
  darkIron: { tones: ["#070606", "#292523", "#7d746a"], shine: 0.25, gloss: 12, wear: 0.4, pits: 0.6 },
  steel: { tones: ["#101216", "#7a7f86", "#f4f3ee"], shine: 0.6, gloss: 22, wear: 0.3, pits: 0.3 },
  brass: { tones: ["#1f1004", "#94641f", "#ffdf96"], shine: 0.5, gloss: 18, wear: 0.34, pits: 0.35 },
  litBrass: { tones: ["#4a2408", "#d99a35", "#fff3c4"], shine: 0.6, gloss: 18, wear: 0.2, pits: 0.3 },
  bone: { tones: ["#2b2114", "#a9997a", "#fbf3da"], shine: 0.12, gloss: 8, wear: 0.4, pits: 0.4 },
  blood: { tones: ["#120202", "#5c0f0c", "#d2492c"], shine: 0.3, gloss: 16, wear: 0.4, pits: 0.4 },
  litBlood: { tones: ["#2a0503", "#96200f", "#ff8a45"], shine: 0.35, gloss: 16, wear: 0.3, pits: 0.4 },
  stone: { tones: ["#0c0b0c", "#3d3a3c", "#928b86"], shine: 0.05, gloss: 6, wear: 0.6, pits: 1.2 },
  leather: { tones: ["#0d0603", "#3f2413", "#94643a"], shine: 0.1, gloss: 8, wear: 0.4, pits: 0.5 },
};
for (const m of Object.values(METAL)) m.tones = m.tones.map(rgb);

const norm = v => { const l = Math.hypot(...v); return v.map(c => c / l); };
const KEY = norm([-0.45, -0.8, 0.85]), UNDER = [0.35, 0.9, 0.45];
const HALF = norm([KEY[0], KEY[1], KEY[2] + 1]);

// --- Canvas -----------------------------------------------------------------------------------------------------------------------

export class Canvas {
  constructor(width, height, scale = 1, sub = 3) {
    Object.assign(this, { width, height, scale, sub });
    this.k = scale * sub; // working pixels per unit
    this.w = Math.round(width * this.k);
    this.h = Math.round(height * this.k);
    this.px = new Float32Array(this.w * this.h * 4); // premultiplied
  }

  mask(svg) {
    const doc = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${this.width} ${this.height}" width="${this.w}" height="${this.h}"><g fill="#fff">${svg}</g></svg>`;
    const { pixels, width, height } = new Resvg(doc).render();
    if (width !== this.w || height !== this.h) throw new Error(`rendered ${width}x${height}, wanted ${this.w}x${this.h}`);
    const a = new Float32Array(this.w * this.h);
    for (let i = 0; i < a.length; i++) a[i] = pixels[i * 4 + 3] / 255;
    return a;
  }

  // `colour(x, y, i)` in units gives [r, g, b, a], laid over what is there. `add` adds light instead.
  paint(alpha, colour, opacity = 1, add = false) {
    const { px, w, h, k } = this, fixed = Array.isArray(colour) ? colour : null;
    for (let y = 0, i = 0; y < h; y++) for (let x = 0; x < w; x++, i++) {
      let a = (alpha ? alpha[i] : 1) * opacity;
      if (a <= 0.0005) continue;
      const c = fixed || colour(x / k, y / k, i), o = i * 4;
      if (c.length > 3) a *= c[3];
      if (add) { // light needs something to fall on: it never makes a clear pixel solid
        for (let j = 0; j < 3; j++) px[o + j] = Math.min(px[o + 3], px[o + j] + c[j] * a);
        continue;
      }
      for (let j = 0; j < 3; j++) px[o + j] = px[o + j] * (1 - a) + c[j] * a;
      px[o + 3] = px[o + 3] * (1 - a) + a;
    }
  }

  // A soft copy of the mask underneath: a shadow or, in a bright colour, a glow.
  halo(svg, { colour = [0, 0, 0], radius = 6, opacity = 0.7, dx = 0, dy = 0, grow = 0 } = {}) {
    let a = typeof svg === "string" ? this.mask(svg) : svg;
    const { w, h, k } = this;
    if (grow > 0) a = this.grown(a, grow);
    if (dx || dy) {
      const b = new Float32Array(a.length), sx = Math.round(dx * k), sy = Math.round(dy * k);
      for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
        const u = x - sx, v = y - sy;
        if (u >= 0 && v >= 0 && u < w && v < h) b[y * w + x] = a[v * w + u];
      }
      a = b;
    }
    this.paint(blur(a, w, h, radius * k), colour, opacity);
  }

  grown(a, by) {
    const out = distance(a.map(v => v < 0.5 ? 1 : 0), this.w, this.h), r = by * this.k, g = new Float32Array(a.length);
    for (let i = 0; i < g.length; i++) g[i] = Math.max(a[i], clamp(r - out[i] + 0.5));
    return g;
  }

  // A worked piece of metal. `bevel` is how far in from the edge the slope runs (Infinity: up to a ridge, as a blade), `depth`
  // how steep it is, `ink` a dark outline, `sunk` turns it into a recess, `tint(x, y)` multiplies, `fire` where the ember light comes from.
  metal(svg, name, { bevel = 4, depth = 1, round = false, ink = 1, shadow = 0, sunk = false, tint, opacity = 1, grain = 1, seed = 0, streak = 1, ember = 0.35, fire = UNDER, level = 0 } = {}) {
    const m = METAL[name], { w, h, k } = this, warm = norm(fire);
    const a = typeof svg === "string" ? this.mask(svg) : svg;
    if (shadow) this.halo(a, { radius: shadow, dy: shadow * 0.6, opacity: 0.75 });
    if (ink) this.paint(this.grown(a, ink), [0.02, 0.012, 0.01], opacity);
    const d = distance(a.map(v => v >= 0.5 ? 1 : 0), w, h);
    let hgt = new Float32Array(d.length);
    const reach = bevel * k;
    for (let i = 0; i < d.length; i++) {
      const t = Math.min(d[i], reach);
      hgt[i] = round ? Math.sqrt(Math.max(0, 1 - (1 - t / reach) ** 2)) * reach : t;
    }
    hgt = blur(hgt, w, h, 0.45 * k);
    const rough = m.pits * grain, sign = sunk ? -1 : 1, [dark, mid, light] = m.tones;
    const lit = i => hgt[i];
    const bump = (x, y) => (fbm((x + seed) / 2.6, y / 2.2, 3) - 0.5) * rough * 1.6;
    this.paint(a, (x, y, i) => {
      const px = i % w, l = px > 0 ? i - 1 : i, r = px < w - 1 ? i + 1 : i, u = i >= w ? i - w : i, dn = i < d.length - w ? i + w : i;
      let gx = (lit(r) - lit(l)) * 0.5 * depth * sign, gy = (lit(dn) - lit(u)) * 0.5 * depth * sign;
      const e = 0.35;
      if (rough) { const b = bump(x, y); gx += (bump(x + e, y) - b) / e * 0.5; gy += (bump(x, y + e) - b) / e * 0.5; }
      const len = Math.hypot(gx, gy, 1), nx = -gx / len, ny = -gy / len, nz = 1 / len;
      const key = Math.max(0, nx * KEY[0] + ny * KEY[1] + nz * KEY[2]) / KEY[2];
      const spec = Math.max(0, nx * HALF[0] + ny * HALF[1] + nz * HALF[2]) ** m.gloss * m.shine;
      const flat = HALF[2] ** m.gloss * m.shine;
      const dirt = fbm((x + seed * 3) / (18 * streak), y / 15, 4), fine = fbm((x + seed) / (2.4 * streak), y / 1.3, 2);
      let t = 0.5 * (0.18 + 0.82 * key) + (spec - flat) * 0.9 + level;
      t *= 1 + (dirt - 0.52) * 2.2 * m.wear * grain + (fine - 0.5) * 0.5 * m.wear * grain;
      t = clamp(t);
      const c = t < 0.5 ? dark.map((v, j) => mix(v, mid[j], t * 2)) : mid.map((v, j) => mix(v, light[j], t * 2 - 1));
      const under = Math.max(0, nx * warm[0] + ny * warm[1] + nz * warm[2] - warm[2] * 0.9) * ember;
      c[0] += under * 0.95; c[1] += under * 0.36; c[2] += under * 0.1;
      if (tint) { const q = tint(x, y); c[0] *= q[0]; c[1] *= q[1]; c[2] *= q[2]; }
      return [clamp(c[0]), clamp(c[1]), clamp(c[2])];
    }, opacity);
    return a;
  }

  // Down to the final size, straight alpha.
  pixels() {
    const W = Math.round(this.width * this.scale), H = Math.round(this.height * this.scale), s = this.sub, out = Buffer.alloc(W * H * 4);
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      let r = 0, g = 0, b = 0, a = 0;
      for (let j = 0; j < s; j++) for (let i = 0; i < s; i++) {
        const o = ((y * s + j) * this.w + x * s + i) * 4;
        r += this.px[o]; g += this.px[o + 1]; b += this.px[o + 2]; a += this.px[o + 3];
      }
      const o = (y * W + x) * 4, q = a > 0 ? 255 / a : 0;
      out[o] = clamp(Math.round(r * q), 0, 255); out[o + 1] = clamp(Math.round(g * q), 0, 255); out[o + 2] = clamp(Math.round(b * q), 0, 255);
      out[o + 3] = clamp(Math.round(a / (s * s) * 255), 0, 255);
    }
    return { W, H, out };
  }

  save(file) {
    const { W, H, out } = this.pixels();
    mkdirSync(dirname(file), { recursive: true });
    writeFileSync(file, png(out, W, H));
    return `${W}x${H}`;
  }
}

export function png(rgba, w, h) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) rgba.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4);
  const chunk = (type, data) => {
    const body = Buffer.concat([Buffer.from(type, "latin1"), data]), b = Buffer.alloc(body.length + 8);
    b.writeUInt32BE(data.length, 0); body.copy(b, 4); b.writeUInt32BE(crc32(body) >>> 0, body.length + 4);
    return b;
  };
  const head = Buffer.alloc(13);
  head.writeUInt32BE(w, 0); head.writeUInt32BE(h, 4); head[8] = 8; head[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk("IHDR", head), chunk("IDAT", deflateSync(raw, { level: 9 })), chunk("IEND", Buffer.alloc(0))]);
}
