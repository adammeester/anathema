// The menus' art: writes Assets/Resources/Menu/*.png (overwriting them).
//
//   cd Tools/IconRender && npm install && npm run menu             (everything)
//   npm run menu -- button logo                                    (only the pictures whose name starts with one of these)
//
// What is stretched over a button, field or panel is drawn at the size of a 1080 high screen and cut in nine by the game: the
// borders are in Assets/Scripts/Net/MenuArt.cs and must match the corners here. The rest is drawn larger and scaled down.
import { Canvas, fbm, mix, smooth, random } from "./relief.mjs";
import { word } from "./letters.mjs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const OUT = process.env.MENU_ART_OUT || fileURLToPath(new URL("../../../Assets/Resources/Menu", import.meta.url));
const only = process.argv.slice(2);
const art = {};

const p = d => `<path d="${d}"/>`;
const circle = (x, y, r) => `<circle cx="${x}" cy="${y}" r="${r}"/>`;
const ring = (x, y, r, t) => `<path fill-rule="evenodd" d="M${x - r},${y} a${r},${r} 0 1 0 ${2 * r},0 a${r},${r} 0 1 0 ${-2 * r},0 Z M${x - r + t},${y} a${r - t},${r - t} 0 1 0 ${2 * (r - t)},0 a${r - t},${r - t} 0 1 0 ${-2 * (r - t)},0 Z"/>`;
const at = (x, y, body, s = 1, turn = 0, sy = Math.abs(s)) => `<g transform="translate(${x} ${y}) rotate(${turn}) scale(${s} ${sy})">${body}</g>`;
const mixed = (a, b, t) => a.map((v, i) => mix(v, b[i], t));
const EMBER = [1, 0.45, 0.12];

// A rectangle with its corners cut, and the band between two of them.
const plate = (x, y, w, h, c) => `M${x + c},${y} L${x + w - c},${y} L${x + w},${y + c} L${x + w},${y + h - c} L${x + w - c},${y + h} L${x + c},${y + h} L${x},${y + h - c} L${x},${y + c} Z`;
const band = (x, y, w, h, c, t) => `<path fill-rule="evenodd" d="${plate(x, y, w, h, c)} ${plate(x + t, y + t, w - 2 * t, h - 2 * t, Math.max(0, c - t * 0.59))}"/>`;
const corners = (w, h, d, one) => [[d, d], [w - d, d], [d, h - d], [w - d, h - d]].map(([x, y]) => one(x, y)).join("");

// --- Buttons -----------------------------------------------------------------------------------------------------------------------

// Every state differs in form as well as colour. Normal: iron in a dull brass edge, riveted. Hover: the edge is lit, with a second line
// inside it and embers along the bottom. Pressed: sunk, the light gone from the top. Disabled: bare iron with empty rivet holes. Chosen:
// brass all over, for dark text.
function button(w, h, { edge, face, cut = 9, rim = 2.6, lit = 0, sunk = false, rivets = true, holes = false, inlay = null, seed = 0, pale = false, level = 0 }) {
  const c = new Canvas(w, h, 1, 4), m = 1.5;
  const y = sunk ? m + 1 : m, tall = h - 2 * m - (sunk ? 1 : 0);
  if (edge) c.metal(band(m, y, w - 2 * m, tall, cut, rim), edge, { bevel: rim * 0.6, depth: 1.1, ink: 1.4, seed, ember: 0.5, streak: 4 });
  else c.metal(band(m, y, w - 2 * m, tall, cut, rim), "darkIron", { bevel: 1, depth: 0.7, ink: 1.4, seed, streak: 4 });
  const g = rim + 1, inner = plate(m + g, y + g, w - 2 * (m + g), tall - 2 * g, cut - g * 0.59);
  c.paint(c.mask(p(plate(m + rim, y + rim, w - 2 * (m + rim), tall - 2 * rim, cut - rim * 0.59))), [0.015, 0.01, 0.01]);
  const a = c.metal(p(inner), face, { bevel: 3, depth: sunk ? 0.9 : 0.75, sunk, ink: 0, seed, streak: 5, grain: holes ? 1.3 : 1, ember: sunk ? 0.6 : 0.25, level: level + (sunk ? -0.12 : holes ? -0.1 : lit * 0.03) });
  // The plate is lighter at the top and darker from its middle line on, where light text goes; dark text wants it even.
  c.paint(a, (x, yy) => { const v = yy / h; return [0, 0, 0, sunk ? 0.2 + 0.6 * (1 - smooth(0, 0.5, v)) : pale ? 0.12 * smooth(0.5, 1, v) : 0.06 + 0.26 * smooth(0.1, 0.6, v)]; });
  if (lit) c.paint(a, (x, yy) => [...EMBER, lit * smooth(0.45, 1, yy / h) ** 2 * (0.75 + 0.5 * fbm(x / 26, 3, 3))], 0.55, true);
  if (sunk) c.paint(a, (x, yy) => [...EMBER, smooth(0.55, 1, yy / h) ** 2], 0.6, true);
  if (inlay) c.metal(band(m + g + 3, y + g + 3, w - 2 * (m + g + 3), tall - 2 * (g + 3), Math.max(1, cut - (g + 3) * 0.59), 1.3), inlay, { bevel: 0.7, depth: 0.6, ink: 0.5, seed: seed + 5, streak: 4 });
  const far = m + g + (inlay ? 9.5 : 7.5);
  if (rivets) c.metal(corners(w, h + (sunk ? 1 : 0), far, (x, q) => circle(x, q, 2.7)), edge || "iron", { bevel: 2.7, round: true, depth: 0.9, ink: 0.9, seed, grain: 0.4 });
  if (holes) {
    c.paint(c.mask(corners(w, h, far, (x, q) => circle(x, q + 0.5, 2.9))), [0.3, 0.27, 0.24], 0.5);
    c.paint(c.mask(corners(w, h, far, (x, q) => circle(x, q, 2.6))), [0.01, 0.01, 0.01]);
  }
  return c;
}
const iron = o => button(256, 72, { edge: "brass", face: "darkIron", seed: 11, ...o });
art.button = () => iron({ level: 0.09 });
art.button_hover = () => iron({ edge: "litBrass", face: "iron", lit: 0.9, inlay: "litBrass" });
art.button_pressed = () => iron({ sunk: true });
art.button_disabled = () => iron({ edge: null, rivets: false, holes: true, seed: 23 });
art.button_chosen = () => iron({ edge: "litBrass", face: "litBrass", rim: 3.4, pale: true, level: -0.02, seed: 31 });
art.button_chosen_hover = () => iron({ edge: "litBrass", face: "litBrass", rim: 3.4, pale: true, level: 0.1, seed: 31, inlay: "blood" });
const primary = o => button(256, 88, { edge: "brass", face: "blood", cut: 13, rim: 4, inlay: "brass", seed: 47, ...o });
art.primary = () => primary({});
art.primary_hover = () => primary({ edge: "litBrass", face: "litBlood", lit: 0.9, inlay: "litBrass" });
art.primary_pressed = () => primary({ sunk: true });
const quiet = o => button(160, 44, { cut: 6, rim: 1.7, rivets: false, seed: 61, face: "darkIron", ...o });
art.quiet = () => quiet({ edge: "iron", level: -0.05 });
art.quiet_hover = () => quiet({ edge: "litBrass", level: 0.12, lit: 0.6 });
art.quiet_pressed = () => quiet({ edge: "brass", sunk: true });
// The chosen one and one that can't be chosen, in rows too low for rivets.
art.quiet_chosen = () => quiet({ edge: "litBrass", face: "litBrass", pale: true, level: -0.02 });
art.quiet_locked = () => quiet({ edge: "iron", level: -0.16 });

// A slot to write in: sunk below the panel. Its rim says whether it is being written in, or still needs to be.
function slot(edge, glow) {
  const [w, h] = [256, 52], c = new Canvas(w, h, 1, 4);
  c.metal(band(1.5, 1.5, w - 3, h - 3, 7, 2.4), edge, { bevel: 1.4, depth: 1, ink: 1.2, seed: 71, streak: 4, sunk: !glow });
  const a = c.mask(p(plate(4, 4, w - 8, h - 8, 5.6)));
  c.paint(a, (x, y) => mixed([0.012, 0.011, 0.013], [0.062, 0.054, 0.05], smooth(2, h - 4, y)));
  if (glow) c.paint(a, (x, y) => [...glow, 0.35 * (1 - smooth(4, 16, Math.min(x, w - x, y, h - y)))], 1, true);
  return c;
}
art.field = () => slot("iron", null);
art.field_focused = () => slot("litBrass", [0.8, 0.5, 0.15]);
art.field_missing = () => slot("litBlood", [1, 0.2, 0.08]);

// A key on the keyboard, for the row of keys along the bottom of a page.
art.key = () => {
  const c = new Canvas(48, 36, 1, 4), key = `<rect x="1.5" y="1.5" width="45" height="33" rx="6"/>`;
  c.metal(key, "iron", { bevel: 3, depth: 0.8, ink: 1.2, seed: 73, level: -0.14 });
  c.metal(`<rect x="5.5" y="4" width="37" height="25" rx="4"/>`, "darkIron", { bevel: 2.5, depth: 0.6, ink: 0.5, seed: 74, sunk: true, grain: 0.4 });
  return c;
};

art.thumb = () => {
  const c = new Canvas(24, 32, 1, 4);
  c.metal(p("M12,1.5 L22,9 L22,23 L12,30.5 L2,23 L2,9 Z"), "litBrass", { bevel: 5, depth: 0.9, ink: 1.3, seed: 5 });
  c.metal(p("M12,10 L16.5,16 L12,22 L7.5,16 Z"), "blood", { bevel: 3, depth: 0.8, ink: 0.8 });
  return c;
};

// --- Panels ------------------------------------------------------------------------------------------------------------------------------

const bracket = (w, h, inset, arm, t) => [[0, 0, 1, 1], [w, 0, -1, 1], [0, h, 1, -1], [w, h, -1, -1]].map(([x, y, sx, sy]) =>
  `<g transform="translate(${x} ${y}) scale(${sx} ${sy}) translate(${inset} ${inset})"><path d="M9,0 L${arm},0 L${arm - 5},${t} L${t + 4},${t} L${t},${t + 4} L${t},${arm - 5} L0,${arm} L0,9 Z"/></g>`).join("");

// What text stands on: nearly opaque, so an arena moving behind it can't be read through the letters.
art.panel = () => {
  const n = 192, c = new Canvas(n, n, 1, 3), edge = (x, y) => Math.min(x, y, n - x, n - y);
  const a = c.mask(p(plate(3, 3, n - 6, n - 6, 13)));
  c.halo(a, { radius: 3, opacity: 0.5 });
  c.paint(a, [0.045, 0.041, 0.043, 0.94]);
  c.paint(a, (x, y) => [0, 0, 0, 0.5 * (1 - smooth(6, 30, edge(x, y)))]);
  c.metal(band(3, 3, n - 6, n - 6, 13, 5), "iron", { bevel: 2.4, depth: 0.9, ink: 1.4, seed: 81, streak: 3 });
  c.metal(band(9.5, 9.5, n - 19, n - 19, 10, 1.5), "brass", { bevel: 0.8, depth: 0.7, ink: 0.7, seed: 82, streak: 4 });
  c.metal(bracket(n, n, 2, 36, 9), "brass", { bevel: 2.6, depth: 0.9, ink: 1.4, seed: 83, shadow: 2 });
  c.metal(corners(n, n, 11.5, (x, y) => circle(x, y, 2.6)), "iron", { bevel: 2.6, round: true, ink: 0.9 });
  return c;
};

// A soft shade behind text that stands on the picture itself.
art.shade = () => {
  const c = new Canvas(128, 64, 1, 1);
  c.paint(null, (x, y) => [0.02, 0.014, 0.014, smooth(0, 40, x) * smooth(0, 40, 128 - x) * smooth(0, 22, y) * smooth(0, 22, 64 - y)]);
  return c;
};

// Under a page's title: two blades running out from a stud.
art.rule = () => {
  const c = new Canvas(600, 28, 2, 2), y = 14;
  c.metal(p(`M300,${y - 3.2} L590,${y} L300,${y + 3.2} L10,${y} Z`), "brass", { bevel: 3, depth: 0.8, ink: 1.4, seed: 91, streak: 5, shadow: 2 });
  c.metal(p(`M262,${y} L284,${y - 6} L316,${y - 6} L338,${y} L316,${y + 6} L284,${y + 6} Z`), "iron", { bevel: 3, depth: 0.9, ink: 1.2, seed: 92 });
  c.metal(p(`M300,2 L312,${y} L300,26 L288,${y} Z`), "litBrass", { bevel: 7, depth: 0.8, ink: 1.4, seed: 93 });
  return c;
};

// The frame of a mode's panel. The picture shows through it; it reaches CARD past the panel, where the glow of the lit one falls.
const CARD = 20;
function card({ edge, rim, glow, sunk }) {
  const n = 280, m = CARD, c = new Canvas(n, n, 1, 3), s = n - 2 * m, deep = (x, y) => Math.min(x, y, n - x, n - y);
  const outer = p(plate(m, m, s, s, 20));
  if (glow) c.halo(outer, { colour: [1, 0.36, 0.08], radius: 11, opacity: 0.75, grow: 2 });
  else c.halo(outer, { radius: 8, opacity: 0.6, dy: 3 });
  const inside = c.mask(p(plate(m + 5, m + 5, s - 10, s - 10, 17)));
  for (let i = 0; i < inside.length; i++) for (let j = 0; j < 4; j++) c.px[i * 4 + j] *= 1 - inside[i];
  c.paint(inside, (x, y) => [0, 0, 0, (sunk ? 0.85 : 0.6) * (1 - smooth(m + 8, m + (sunk ? 44 : 30), deep(x, y)))]);
  if (glow) c.paint(inside, (x, y) => [1, 0.4, 0.1, 0.4 * (1 - smooth(m + 8, m + 34, deep(x, y)))]);
  c.metal(band(m, m, s, s, 20, 9), rim, { bevel: 4, depth: 0.9, ink: 1.8, seed: 101, streak: 3 });
  c.metal(band(m + 10, m + 10, s - 20, s - 20, 14.5, 2.4), edge, { bevel: 1.2, depth: 0.8, ink: 1, seed: 102, streak: 4 });
  c.metal(bracket(n, n, m - 3, 52, 14), edge, { bevel: 4, depth: 0.9, ink: 1.8, seed: 103, shadow: 3 });
  const studs = [[13, 13], [37, 7], [7, 37]].map(([x, y]) => [m - 3 + x, m - 3 + y]);
  c.metal(studs.map(([x, y]) => circle(x, y, 3) + circle(n - x, y, 3) + circle(x, n - y, 3) + circle(n - x, n - y, 3)).join(""), "iron", { bevel: 3, round: true, ink: 1, grain: 0.5 });
  return c;
}
art.card = () => card({ edge: "brass", rim: "iron" });
art.card_hover = () => card({ edge: "litBrass", rim: "steel", glow: true });
art.card_pressed = () => card({ edge: "brass", rim: "darkIron", sunk: true });

// --- Lettering ----------------------------------------------------------------------------------------------------------------------------

const KERN = { AN: -5, NA: -5, AT: -12, TH: -1, MA: -5, EM: 1, AR: -2, RE: -3, SI: 2 };
const SKULL = `<path fill-rule="evenodd" d="M-26,-6 Q-27,-33 0,-33 Q27,-33 26,-6 Q26,7 17,12 L15,24 Q8,28 0,28 Q-8,28 -15,24 L-17,12 Q-26,7 -26,-6 Z"/>`;
function skull(c, x, y, s) {
  c.metal(at(x, y, SKULL, s), "bone", { bevel: 13 * s, depth: 0.95, round: true, ink: 1.6 * s + 0.6, shadow: 3 * s, seed: 7 });
  const dark = [0.05, 0.03, 0.025];
  c.halo(at(x, y, `<ellipse cx="-10" cy="-3" rx="8" ry="7.2"/><ellipse cx="10" cy="-3" rx="8" ry="7.2"/>`, s), { colour: dark, radius: 1.6 * s, opacity: 0.9 });
  c.paint(c.mask(at(x, y, p("M-17.5,-7 Q-8,-11 -3,-4 Q-3,5 -10,5 Q-18,4 -17.5,-7 Z") + p("M17.5,-7 Q8,-11 3,-4 Q3,5 10,5 Q18,4 17.5,-7 Z") + p("M0,4.5 L-3.8,12 L0,10.5 L3.8,12 Z"), s)), dark);
  c.paint(c.mask(at(x, y, [-9, -4.5, 0, 4.5, 9].map(t => `<rect x="${t - 0.6}" y="16" width="1.2" height="10"/>`).join("") + `<rect x="-14" y="15.4" width="28" height="1.3"/>`, s)), dark, 0.8);
  c.halo(at(x, y, circle(-9.5, -2, 1.6) + circle(9.5, -2, 1.6), s), { colour: [1, 0.3, 0.08], radius: 1.7 * s, opacity: 1 });
}
function lettering(c, body, lift) {
  c.halo(body, { radius: 9, opacity: 0.85, grow: 3 });
  c.metal(c.grown(c.mask(body), 2.4), "darkIron", { bevel: 2, depth: 1, ink: 2, seed: 110 });
  c.metal(body, "litBrass", { bevel: Infinity, depth: 0.95, ink: 0.8, seed: 111, ember: 0.7, level: 0.05, tint: lift });
}

const LOGO = 980;
art.logo = () => {
  const c = new Canvas(LOGO, 214, 2, 2), size = 120, mid = LOGO / 2, x = mid - word("ANATHEMA", 0, 0, size, 9, KERN).width / 2;
  const t = word("ANATHEMA", x, 34, size, 9, KERN);
  c.halo(t.body, { colour: [0.75, 0.14, 0.04], radius: 15, opacity: 0.4, grow: 3 });
  // Lit from above, glowing red towards the foot, as if over a brazier.
  lettering(c, t.body, (_, y) => { const v = smooth(34 + size * 0.45, 34 + size * 1.05, y); return [1, mix(1, 0.66, v), mix(1, 0.42, v)]; });
  const y = 184;
  c.metal(p(`M${mid},${y - 5} L${mid + 380},${y} L${mid},${y + 5} L${mid - 380},${y} Z`), "brass", { bevel: 4, depth: 0.9, ink: 1.8, seed: 120, streak: 4, shadow: 3 });
  for (const s of [-1, 1]) c.metal(at(mid, y, p("M22,-13 L96,-5 L118,0 L96,5 L22,13 Z") + p("M118,0 L128,-7 L142,0 L128,7 Z"), s, 0, 1), "steel", { bevel: 7, depth: 0.8, ink: 1.8, seed: 121, shadow: 3 });
  skull(c, mid, y - 2, 0.82);
  return c;
};
const name = text => () => {
  const c = new Canvas(Math.ceil(word(text, 0, 0, 72, 9, KERN).width) + 48, 116, 2, 2);
  lettering(c, word(text, 24, 20, 72, 9, KERN).body);
  return c;
};
art.word_arena = name("ARENA");
art.word_siege = name("SIEGE");
art.word_settings = name("SETTINGS");

// --- The modes' pictures --------------------------------------------------------------------------------------------------------------------
// 600 x 520 behind the frame. The subject stands in the upper part; from y 320 down it fades, for the name and the text.

const SCENE = [600, 520];
function sky(c, cx, cy, warm, cold, reach) {
  c.paint(null, (x, y) => {
    const d = Math.hypot((x - cx) / 1.25, y - cy) / reach, smoke = fbm(x / 95, y / 60, 5), wisp = fbm(x / 34 + 9, y / 22, 4);
    const t = Math.max(0, 1 - d) ** 1.6 * (0.45 + 1.1 * smoke);
    return [...mixed(cold.map(v => v * (0.6 + 0.8 * smoke)), warm, Math.min(1, t * (0.75 + 0.5 * wisp))), 1];
  });
}
function fade(c, from, to) { c.paint(null, (x, y) => [0.028, 0.02, 0.02, 0.99 * smooth(from, to, y)]); }
function embers(c, seed, count, box, colour = [1, 0.55, 0.18]) {
  const r = random(seed); let small = "", big = "";
  for (let i = 0; i < count; i++) {
    const x = box[0] + r() * box[2], y = box[1] + r() * box[3], s = 0.6 + r() ** 3 * 2.2, turn = r() * 60 - 30;
    const one = `<ellipse cx="${x}" cy="${y}" rx="${s * 0.7}" ry="${s * 1.5}" transform="rotate(${turn} ${x} ${y})"/>`;
    small += one; if (s > 1.2) big += one;
  }
  c.halo(big, { colour: [1, 0.3, 0.05], radius: 4, opacity: 1, grow: 1.2 });
  c.paint(c.mask(small), colour, 0.95);
}

const BLADE = { // both point up, with the hand at 0,0
  sword(c, x, y, turn, s) {
    const put = body => at(x, y, body, s, turn);
    c.metal(put(p("M-15,-26 L-12,-196 L0,-226 L12,-196 L15,-26 Z")), "steel", { bevel: Infinity, depth: 0.85, ink: 2, shadow: 5, seed: 201, streak: 0.6 });
    c.metal(put(p("M-3.2,-34 L-2.2,-168 L0,-176 L2.2,-168 L3.2,-34 Z")), "darkIron", { bevel: 3, depth: 0.8, sunk: true, ink: 0.4 });
    c.metal(put(p("M-46,-34 L-38,-26 L-14,-27 L0,-33 L14,-27 L38,-26 L46,-34 L50,-20 L40,-12 L14,-12 L0,-5 L-14,-12 L-40,-12 L-50,-20 Z")), "litBrass", { bevel: 5, depth: 0.9, ink: 1.8, shadow: 4, seed: 202 });
    c.metal(put(`<rect x="-7" y="-10" width="14" height="52" rx="3"/>`), "leather", { bevel: 6, round: true, ink: 1.6, seed: 203 });
    c.metal(put([0, 11, 22, 33].map(t => p(`M-8,${t} L8,${t - 6} L8,${t - 2.5} L-8,${t + 3.5} Z`)).join("")), "brass", { bevel: 1.5, ink: 0.6 });
    c.metal(put(p("M0,38 L12,48 L8,62 L0,68 L-8,62 L-12,48 Z")), "litBrass", { bevel: 7, depth: 0.9, ink: 1.8 });
    c.metal(put(circle(0, -21, 6)), "litBlood", { bevel: 6, round: true, ink: 1.2, grain: 0.2, level: 0.1 });
  },
  chainsword(c, x, y, turn, s) {
    const put = body => at(x, y, body, s, turn);
    let teeth = "";
    for (let t = -40; t > -196; t -= 14) teeth += p(`M17,${t} L31,${t - 9} L17,${t - 11} Z`) + p(`M-17,${t} L-31,${t - 9} L-17,${t - 11} Z`);
    teeth += p("M-13,-206 L-15,-226 L-3,-214 Z") + p("M13,-206 L15,-226 L3,-214 Z");
    c.metal(put(teeth), "steel", { bevel: 3, depth: 0.9, ink: 1.8, shadow: 4, seed: 211 });
    c.metal(put(p("M-21,-28 L-21,-196 Q-19,-216 0,-218 Q19,-216 21,-196 L21,-28 Z")), "iron", { bevel: 6, depth: 0.9, ink: 1.8, seed: 212, level: -0.05 });
    c.metal(put(p("M-12,-52 L-12,-192 Q-10,-204 0,-205 Q10,-204 12,-192 L12,-52 Z")), "blood", { bevel: 3, depth: 0.9, ink: 1.2, seed: 213, level: 0.07 });
    c.metal(put([-76, -104, -132, -160, -186].map(t => circle(0, t, 4.4)).join("")), "darkIron", { bevel: 3, sunk: true, ink: 0.8 });
    c.metal(put(p("M-25,-46 L25,-46 L30,-36 L30,-20 L40,-26 L38,-12 L22,-5 L-22,-5 L-38,-12 L-40,-26 L-30,-20 L-30,-36 Z")), "brass", { bevel: 5, depth: 0.9, ink: 1.8, shadow: 4, seed: 214 });
    c.metal(put([-1, 0, 1].map(t => `<rect x="${t * 13 - 4}" y="-39" width="8" height="13" rx="2"/>`).join("")), "darkIron", { bevel: 2, sunk: true, ink: 0.6 });
    c.metal(put(`<rect x="-8" y="-8" width="16" height="52" rx="3"/>`), "leather", { bevel: 7, round: true, ink: 1.6, seed: 215 });
    c.metal(put([2, 14, 26, 38].map(t => `<rect x="-9" y="${t}" width="18" height="3.4" rx="1"/>`).join("")), "iron", { bevel: 1.5, ink: 0.6 });
    c.metal(put(p("M-13,42 L13,42 L10,60 L-10,60 Z")), "iron", { bevel: 5, ink: 1.8 });
  },
};

art.mode_arena = () => {
  const c = new Canvas(...SCENE, 1.5, 2), cx = 300, cy = 166;
  sky(c, cx, cy + 6, [0.86, 0.25, 0.06], [0.07, 0.045, 0.045], 270);
  // The arena's floor stood on end behind the weapons: rings and spokes of worn stone.
  const floor = c.mask(circle(cx, cy, 152));
  c.halo(floor, { radius: 16, opacity: 0.8 });
  c.metal(floor, "stone", { bevel: 8, depth: 0.9, ink: 2, seed: 221, level: -0.13 });
  let lines = ring(cx, cy, 131, 4) + ring(cx, cy, 96, 3);
  for (let i = 0; i < 12; i++) lines += at(cx, cy, `<rect x="-1.4" y="-150" width="2.8" height="${i % 3 ? 22 : 56}"/>`, 1, i * 30);
  c.metal(lines, "darkIron", { bevel: 2, sunk: true, depth: 1, ink: 0.8, level: -0.05 });
  c.metal(ring(cx, cy, 152, 8), "brass", { bevel: 4, depth: 0.9, ink: 1.6, seed: 222, level: -0.06 });
  let studs = ""; for (let i = 0; i < 24; i++) studs += circle(cx + Math.cos((i + 0.5) * Math.PI / 12) * 148, cy + Math.sin((i + 0.5) * Math.PI / 12) * 148, 2.2);
  c.metal(studs, "iron", { bevel: 2.2, round: true, ink: 0.7 });
  c.paint(floor, (x, y) => [0.9, 0.26, 0.06, 0.5 * Math.max(0, 1 - Math.hypot(x - cx, y - cy) / 120) ** 1.3], 1, true);
  BLADE.chainsword(c, cx - 100, cy + 108, 43, 1.3);
  BLADE.sword(c, cx + 100, cy + 108, -43, 1.32);
  // The boss where they cross.
  let spikes = ""; for (let i = 0; i < 8; i++) spikes += at(cx, cy, p(i % 2 ? "M-6,-40 L0,-56 L6,-40 Z" : "M-7,-40 L0,-68 L7,-40 Z"), 1, i * 45);
  c.metal(spikes, "iron", { bevel: Infinity, depth: 0.9, ink: 2, shadow: 4, seed: 231 });
  c.metal(circle(cx, cy, 47), "iron", { bevel: 6, depth: 0.9, ink: 2, shadow: 6, seed: 232 });
  c.metal(ring(cx, cy, 40, 4.5), "litBrass", { bevel: 2.5, depth: 0.9, ink: 1, seed: 233 });
  c.metal(circle(cx, cy, 35), "blood", { bevel: 4, sunk: true, ink: 1, seed: 234, level: -0.08 });
  let bolts = ""; for (let i = 0; i < 8; i++) bolts += circle(cx + Math.cos((i + 0.5) * Math.PI / 4) * 43.7, cy + Math.sin((i + 0.5) * Math.PI / 4) * 43.7, 2.2);
  c.metal(bolts, "litBrass", { bevel: 2.2, round: true, ink: 0.7 });
  skull(c, cx, cy + 2, 0.96);
  embers(c, 4, 90, [20, 30, 560, 330]);
  fade(c, 296, 378);
  return c;
};

// One of a horde, seen from the chest up against the light: a horned helm between spiked shoulders, and a weapon held high.
const FOE = p("M-13,-93 Q0,-101 13,-93 L17,-72 L13,-55 L5,-47 L0,-52 L-5,-47 L-13,-55 L-17,-72 Z") +
  [1, -1].map(s => at(0, 0, p("M9,-96 Q24,-98 29,-124 Q38,-98 15,-84 Z") + p("M0,-56 L15,-60 L26,-56 L36,-72 L39,-54 L52,-62 L49,-44 Q58,-36 56,-20 L58,110 L0,110 Z"), s, 0, 1)).join("");
const ARMS = [
  p("M43,110 L48,110 L51,-96 L46,-100 L45,-112 L54,-150 L63,-112 L62,-100 L56,-96 L53,110 Z") + p("M49,-104 L36,-112 L40,-98 Z") + p("M58,-104 L71,-112 L67,-98 Z"),
  p("M36,110 L42,110 L56,-84 L49,-84 Z") + p("M46,-72 L62,-72 L78,-88 L72,-94 L80,-104 L70,-108 L76,-122 L62,-116 L64,-146 L50,-112 L46,-90 Z"),
  p("M44,110 L49,110 L49,-128 L44,-128 Z") + p("M48,-122 Q76,-134 78,-102 Q80,-86 70,-74 Q66,-92 48,-90 Z") + p("M46,-122 L30,-114 L34,-104 L46,-96 Z") + p("M42,-126 L46.5,-150 L51,-126 Z"),
];

art.mode_siege = () => {
  const c = new Canvas(...SCENE, 1.5, 2), cx = 300;
  sky(c, cx, 168, [0.95, 0.5, 0.14], [0.05, 0.05, 0.065], 285);
  let rays = ""; for (let i = 0; i < 24; i++) if (i < 10 || i > 14) rays += at(cx, 158, p(i % 2 ? "M-3,-96 L0,-132 L3,-96 Z" : "M-4.5,-96 L0,-158 L4.5,-96 Z"), 1, i * 15);
  c.halo(rays, { radius: 6, opacity: 0.6 });
  c.metal(rays, "brass", { bevel: Infinity, depth: 0.8, ink: 1.4, seed: 301, level: -0.02 });
  c.metal(ring(cx, 158, 104, 10), "brass", { bevel: 4, depth: 0.9, ink: 1.6, seed: 302 });
  c.metal(ring(cx, 158, 97, 2), "darkIron", { bevel: 1, sunk: true, ink: 0.4 });
  // Towers either side, the gable between them.
  const both = body => [1, -1].map(s => at(cx, 0, body, s, 0, 1)).join("");
  c.metal(both(p("M54,268 L54,120 L49,120 L49,110 L58,110 L68,44 L78,110 L87,110 L87,120 L82,120 L82,268 Z")), "stone", { bevel: 6, depth: 0.95, ink: 2, shadow: 6, seed: 303, level: 0.04 });
  c.metal(both(p("M49,109 L87,109 L87,121 L49,121 Z") + p("M50,176 L86,176 L86,184 L50,184 Z") + p("M66,50 L68,30 L70,50 Z")), "brass", { bevel: 3, depth: 0.9, ink: 1.4, seed: 304 });
  c.metal(both(p("M63,166 L63,138 Q63,130 68,126 Q73,130 73,138 L73,166 Z") + p("M63,240 L63,206 Q63,198 68,194 Q73,198 73,206 L73,240 Z")), "darkIron", { bevel: 3, sunk: true, ink: 1, level: -0.1 });
  c.metal(p("M246,268 L246,142 L240,142 L300,48 L360,142 L354,142 L354,268 Z"), "stone", { bevel: 7, depth: 0.95, ink: 2, shadow: 6, seed: 305, level: 0.06 });
  c.metal(p("M236,146 L300,42 L364,146 L352,146 L300,62 L248,146 Z"), "brass", { bevel: 5, depth: 0.9, ink: 1.8, shadow: 3, seed: 306 });
  // The arch, and what burns in it.
  const arch = "M264,268 L264,166 Q264,122 300,92 Q336,122 336,166 L336,268 Z";
  c.metal(`<path fill-rule="evenodd" d="M257,268 L257,164 Q257,116 300,82 Q343,116 343,164 L343,268 Z ${arch}"/>`, "litBrass", { bevel: 3.5, depth: 0.9, ink: 1.4, seed: 307 });
  const hollow = c.mask(p(arch));
  c.paint(hollow, (x, y) => mixed([1, 0.72, 0.3], [0.2, 0.05, 0.02], smooth(10, 92, Math.hypot((x - cx) * 1.5, y - 192))));
  const flame = (s, colour, blurBy, up) => c.halo(at(cx, 236, p("M0,0 Q-26,-4 -24,-30 Q-22,-48 -10,-60 Q-12,-44 -4,-44 Q-8,-72 8,-98 Q6,-74 16,-60 Q20,-66 19,-74 Q30,-52 25,-28 Q22,-4 0,0 Z"), s, 0, s * up), { colour, radius: blurBy, opacity: 1 });
  flame(1.05, [1, 0.38, 0.06], 5, 1); flame(0.92, [1, 0.55, 0.12], 1.4, 1); flame(0.66, [1, 0.8, 0.35], 1.4, 0.95); flame(0.4, [1, 0.97, 0.8], 1.4, 0.9);
  c.metal(p("M270,232 L330,232 L322,250 L310,254 L312,268 L288,268 L290,254 L278,250 Z"), "iron", { bevel: 4, depth: 0.9, ink: 1.6, seed: 308 });
  c.metal(p("M266,229 L334,229 L332,236 L268,236 Z"), "litBrass", { bevel: 2.5, ink: 1.2 });
  c.metal(at(cx, 32, p("M0,-26 L4,-8 L18,-4 L4,2 L0,34 L-4,2 L-18,-4 L-4,-8 Z")), "litBrass", { bevel: 6, depth: 0.9, ink: 1.6 });
  c.metal(p("M196,284 L404,284 L410,302 L190,302 Z"), "stone", { bevel: 4, depth: 0.9, ink: 1.8, seed: 310 });
  c.metal(p("M210,267 L390,267 L396,285 L204,285 Z"), "stone", { bevel: 4, depth: 0.9, ink: 1.8, seed: 311, level: 0.05 });
  // Firelight thrown out of the arch.
  c.paint(null, (x, y) => [1, 0.5, 0.14, 0.42 * Math.max(0, 1 - Math.hypot((x - cx) * 0.9, y - 214) / 190) ** 2], 1, true);
  // What it holds out against, from both sides, larger the nearer it is; the fire lights the side turned to it.
  const horde = [[196, 306, 0.5, 0], [404, 306, -0.5, 1], [158, 322, 0.68, 2], [444, 322, -0.68, 0], [106, 340, 0.92, 1], [496, 340, -0.92, 2], [40, 366, 1.24, 0], [562, 366, -1.24, 1]];
  for (const [x, y, s, arm] of horde) {
    const near = Math.abs(s), body = at(x, y, ARMS[arm] + FOE, s), toFire = [cx - x, -60, 90];
    c.halo(body, { radius: 4, opacity: 0.6, grow: 0.5 });
    c.metal(body, "darkIron", { bevel: 4 * near, depth: 1.2, ink: 1.4, seed: 320 + x, level: -0.3, grain: 0.55, ember: 1.35, fire: toFire });
    const eyes = [1, -1].map(m => at(0, 0, p("M2.5,-70 L12,-76.5 L10.5,-69 Z"), m, 0, 1)).join("");
    c.halo(at(x, y, eyes, s), { colour: [1, 0.1, 0.03], radius: 3 * near, opacity: 1, grow: 1.4 });
    c.paint(c.mask(at(x, y, eyes, s)), [1, 0.55, 0.22]);
  }
  embers(c, 9, 80, [20, 20, 560, 330]);
  fade(c, 286, 376);
  return c;
};

// --- Run ------------------------------------------------------------------------------------------------------------------------------

for (const [key, make] of Object.entries(art)) {
  if (only.length && !only.some(o => key.startsWith(o))) continue;
  console.log(key, make().save(join(OUT, key + ".png")));
}
