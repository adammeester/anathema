// The lettering of the menu's logo and mode names, drawn for the game: narrow, thorned capitals 100 high, as cut from metal.
// Each letter is a set of overlapping SVG paths and the room it takes; only the letters in use exist.
const stem = (x, w, { top = 0, bot = 100, l = 7, r = 7, thorn = "" } = {}) =>
  `<path d="M${x - l},${top} L${x + w + r},${top} Q${x + w},${top + 6} ${x + w - 0.5},${top + 24} L${x + w - 0.5},${bot - 24} Q${x + w},${bot - 6} ${x + w + r},${bot} L${x - l},${bot} Q${x},${bot - 6} ${x + 0.5},${bot - 24} L${x + 0.5},${top + 24} Q${x},${top + 6} ${x - l},${top} Z"/>` +
  (thorn.includes("l") ? `<path d="M${x + 2},40 L${x - 6.5},50 L${x + 2},60 Z"/>` : "") + (thorn.includes("r") ? `<path d="M${x + w - 2},40 L${x + w + 6.5},50 L${x + w - 2},60 Z"/>` : "");
const path = d => `<path d="${d}"/>`;

export const LETTERS = {
  A: { w: 92, body: path("M36,6 L47,-9 L58,10 L80,82 Q84,95 95,100 L55,100 Q62,96 60,86 L38,18 Z") + path("M47,-9 L50,24 L25,84 Q22,95 30,100 L-3,100 Q8,95 13,83 L38,12 Z") + path("M20,62 L70,62 L72,71 L51,71 L46,84 L41,71 L16,71 Z") },
  N: { w: 88, body: stem(6, 9, { l: 9, r: 4 }) + path("M-3,0 L24,0 L84,82 L84,110 L70,94 L10,14 Z") + stem(74, 10, { l: 6, r: 8, bot: 100 }) },
  T: { w: 80, body: path("M-1,-3 L81,-3 L83,27 L77,27 Q72,11 60,11 L20,11 Q8,11 3,27 L-3,27 Z") + stem(30, 20, { top: 2, l: 6, r: 6, thorn: "lr" }) + path("M32,2 L40,-13 L48,2 Z") },
  H: { w: 88, body: stem(6, 19, { thorn: "l" }) + stem(63, 19, { thorn: "r" }) + path("M22,46 L37,46 L44,38 L51,46 L66,46 L66,55 L51,55 L44,63 L37,55 L22,55 Z") },
  E: { w: 74, body: stem(6, 20, { r: 3, thorn: "l" }) + path("M14,0 L68,0 L71,27 L65,27 Q61,10 46,10 L14,10 Z") + path("M20,45 L46,45 Q51,45 53,36 L58,36 L58,64 L53,64 Q51,55 46,55 L20,55 Z") + path("M14,100 L72,100 L76,71 L70,71 Q65,90 48,90 L14,90 Z") },
  M: { w: 116, body: path("M-3,0 L26,0 Q18,8 17,40 L16,80 Q17,95 25,100 L-3,100 Q6,95 7,80 L8,20 Q7,6 -3,0 Z") + path("M12,0 L30,0 L60,68 L56,92 L51,92 Z") + path("M56,92 L52,72 L84,0 L98,0 Z") + stem(86, 20, { l: 2, r: 7, thorn: "r" }) },
  R: { w: 88, body: stem(6, 20, { r: 5, thorn: "l" }) + `<path fill-rule="evenodd" d="M16,0 L46,0 Q76,1 76,26 Q76,51 48,54 L16,54 Z M25,9 L41,9 Q55,10 55,27 Q55,44 41,45 L25,45 Z"/>` + path("M34,50 L56,48 Q66,78 82,93 Q88,99 97,101 L86,109 Q72,106 64,94 Z") },
  S: { w: 70, body: path("M62,-4 L62,28 L56,28 Q51,9 37,8.5 Q24,8.5 24,20 Q24,29 38,37 L50,44 Q69,55 69,74 Q69,102 36,102 Q22,102 13,96 L5,104 L4,68 L10,68 Q15,92 34,92 Q49,92 49,79 Q49,69 35,61 L22,53 Q4,43 4,26 Q4,-2 35,-2 Q47,-2 54,4 Z") },
  I: { w: 34, body: stem(7, 20, { thorn: "lr" }) },
  G: { w: 88, body: path("M76,-4 L76,30 L70,30 Q64,8.5 46,8.5 Q25,8.5 25,50 Q25,91.5 46,91.5 Q55,91.5 57,86 L57,68 Q57,61 48,60 L48,54 L88,54 L88,60 Q78,61 78,68 L78,90 Q72,96 78,108 Q68,98 58,100 Q52,102 45,102 Q3,102 3,50 Q3,-2 45,-2 Q59,-2 68,5 Z") },
};

// A word `height` high with its left edge and cap line at x, y. Returns its shapes and width; `gap` is in letter units.
export function word(text, x, y, height, gap = 9, kern = {}) {
  const s = height / 100;
  let at = 0, body = "";
  [...text].forEach((c, i) => {
    if (i) at += gap + (kern[text[i - 1] + c] || 0);
    body += `<g transform="translate(${x + at * s} ${y}) scale(${s})">${LETTERS[c].body}</g>`;
    at += LETTERS[c].w;
  });
  return { body, width: at * s };
}
