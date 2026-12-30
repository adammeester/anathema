// The pictures of Siege's equipment: writes Art/SiegeItems/*.svg (overwriting them); then `npm run render -- SiegeItems`.
// Items have a square frame of their own, so they can't be taken for abilities (round, with a skull). A picture is put
// together when it is drawn: a back and a frame for the item's tier (back_*, frame_*) with its line's art in between.
// slot_* are plain white shapes, tinted when drawn, for places with nothing in them.
import { mkdirSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const OUT = fileURLToPath(new URL("../../../Art/SiegeItems", import.meta.url));
mkdirSync(OUT, { recursive: true });

const INK = "#0d0a08";
const DEFS = `<defs>
<linearGradient id="steel" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#eef1f4"/><stop offset="0.45" stop-color="#9aa3ab"/><stop offset="1" stop-color="#454c54"/></linearGradient>
<linearGradient id="steelV" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#dfe4e8"/><stop offset="0.5" stop-color="#8b949c"/><stop offset="1" stop-color="#3c434a"/></linearGradient>
<linearGradient id="gold" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffe6a0"/><stop offset="0.5" stop-color="#d49a36"/><stop offset="1" stop-color="#6d4512"/></linearGradient>
<linearGradient id="silver" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffffff"/><stop offset="0.5" stop-color="#b3bccb"/><stop offset="1" stop-color="#565e70"/></linearGradient>
<linearGradient id="iron" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#8a8d92"/><stop offset="0.5" stop-color="#53565c"/><stop offset="1" stop-color="#26282c"/></linearGradient>
<linearGradient id="wood" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#8a5a30"/><stop offset="0.5" stop-color="#5e3a1c"/><stop offset="1" stop-color="#34200f"/></linearGradient>
<linearGradient id="hide" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#b47a45"/><stop offset="0.55" stop-color="#7a4a26"/><stop offset="1" stop-color="#412512"/></linearGradient>
<linearGradient id="moss" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#7d9a55"/><stop offset="0.6" stop-color="#48602f"/><stop offset="1" stop-color="#243218"/></linearGradient>
<linearGradient id="robe" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#8a63c4"/><stop offset="0.55" stop-color="#523480"/><stop offset="1" stop-color="#26153f"/></linearGradient>
<linearGradient id="bone" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#fbf4dc"/><stop offset="0.6" stop-color="#cdbf98"/><stop offset="1" stop-color="#8a7a55"/></linearGradient>
<linearGradient id="flame" x1="0" y1="1" x2="0" y2="0"><stop offset="0" stop-color="#ff5a12"/><stop offset="0.55" stop-color="#ffae2b"/><stop offset="1" stop-color="#fff3b0"/></linearGradient>
<radialGradient id="ruby" cx="0.38" cy="0.3" r="0.8"><stop offset="0" stop-color="#ffb3a6"/><stop offset="0.35" stop-color="#e0302f"/><stop offset="1" stop-color="#5a0710"/></radialGradient>
<radialGradient id="sapphire" cx="0.38" cy="0.3" r="0.8"><stop offset="0" stop-color="#d9f2ff"/><stop offset="0.35" stop-color="#3f97f0"/><stop offset="1" stop-color="#0b2a68"/></radialGradient>
<radialGradient id="amethyst" cx="0.38" cy="0.3" r="0.8"><stop offset="0" stop-color="#f6dcff"/><stop offset="0.35" stop-color="#a653ee"/><stop offset="1" stop-color="#36105f"/></radialGradient>
<radialGradient id="emerald" cx="0.38" cy="0.3" r="0.8"><stop offset="0" stop-color="#ddffd9"/><stop offset="0.35" stop-color="#38b45c"/><stop offset="1" stop-color="#0b4423"/></radialGradient>
<filter id="blur" x="-60%" y="-60%" width="220%" height="220%"><feGaussianBlur stdDeviation="5"/></filter>
<filter id="blur2" x="-60%" y="-60%" width="220%" height="220%"><feGaussianBlur stdDeviation="2"/></filter>
</defs>`;

const save = (name, body) => writeFileSync(join(OUT, name + ".svg"),
  `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 100 100">\n${DEFS}\n${body}\n</svg>\n`);
const halo = (x, y, r, c, op = 0.55) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${c}" opacity="${op}" filter="url(#blur)"/>`;
const shine = (d, w = 1.4, op = 0.75) => `<path d="${d}" fill="none" stroke="#fff" stroke-width="${w}" stroke-linecap="round" opacity="${op}"/>`;
const ink = `stroke="${INK}" stroke-width="2" stroke-linejoin="round"`;
const sparks = (pts, c) => pts.map(([x, y, r = 3]) =>
  `<path d="M${x},${y - r} L${x + r * 0.28},${y - r * 0.28} L${x + r},${y} L${x + r * 0.28},${y + r * 0.28} L${x},${y + r} L${x - r * 0.28},${y + r * 0.28} L${x - r},${y} L${x - r * 0.28},${y - r * 0.28} Z" fill="${c}"/>`).join("");

// --- Backs and frames, one per tier and one per tier of recipes; trinkets and artefacts have theirs --------------------------------------------------------------

const TIERS = {
  1: { back: "#4a3524", metal: ["#d9a878", "#96653a", "#4c2f18"], pips: 1 },
  2: { back: "#30465c", metal: ["#f2f7ff", "#9fb3c9", "#4d5c70"], pips: 2 },
  3: { back: "#6a4a12", metal: ["#fff0b8", "#e6ae3c", "#7c5210"], pips: 3 },
  trinket: { back: "#432a66", metal: ["#ecd8ff", "#a47ad8", "#4a2d74"], pips: 0 },
  forged1: { back: "#3d4a1c", metal: ["#f0f8c0", "#a3b85a", "#48561f"], pips: 1, crest: 1, gem: "#f4ffcf" },
  forged2: { back: "#1c3a74", metal: ["#dfeaff", "#6f9cec", "#23407c"], pips: 2, crest: 2, gem: "#dce9ff" },
  forged3: { back: "#0f5560", metal: ["#e6feff", "#4fc3cf", "#125059"], pips: 3, crest: 3, gem: "#c9fbff" },
  forged4: { back: "#7a2410", metal: ["#ffe9c0", "#ff8444", "#7c2410"], pips: 4, crest: 4, gem: "#fff0b0" },
  artefact: { back: "#74142f", metal: ["#fff6f0", "#f3abb6", "#7c2438"], pips: 0, laurels: true },
  empty: { back: "#15130f", metal: ["#5d564b", "#3f3a32", "#201d19"], pips: 0 },
};
// Over the edge of a forged item's frame, so it stands out from a shop tier by its outline and not only by its colour. Each tier
// of recipes adds to it: studs at the sides, a point at the top, a crest, horns.
const crest = (tier, gem) => {
  const metal = `fill="url(#m)" stroke="${INK}" stroke-width="1.4" stroke-linejoin="round"`;
  const studs = `<path d="M3,50 L7,44.5 L11,50 L7,55.5 Z M97,50 L93,44.5 L89,50 L93,55.5 Z" ${metal}/>`;
  const horns = `<path d="M31,11 Q18,9 14,-1 Q26,3 36,4 Z M69,11 Q82,9 86,-1 Q74,3 64,4 Z" ${metal}/><path d="M3,40 L-1,34 L10,37 L11,63 L-1,66 L3,60 Z M97,40 L101,34 L90,37 L89,63 L101,66 L97,60 Z" ${metal}/>`;
  const top = tier === 1 ? "" : tier === 2 ? `<path d="M38,9.5 L44,5 L50,0 L56,5 L62,9.5 Q56,13.5 50,13.5 Q44,13.5 38,9.5 Z" ${metal}/>`
    : `<path d="M29,9.5 Q36,9 40,3.5 L44.5,6 L50,-0.5 L55.5,6 L60,3.5 Q64,9 71,9.5 Q60,14.5 50,14.5 Q40,14.5 29,9.5 Z" ${metal}/>`;
  const stone = tier === 1 ? "" : `<path d="M50,4 L54,8.6 L50,13 L46,8.6 Z" fill="${gem}" stroke="${INK}" stroke-width="1"/>`;
  return (tier === 4 ? horns : "") + studs + top + stone;
};

// An artefact's frame is won, not made: wings and a star over the top, laurels along the bottom, and light inside its edge.
const laurels = () => {
  const metal = `fill="url(#m)" stroke="${INK}" stroke-width="1.4" stroke-linejoin="round"`;
  const feather = (long, r) => `<path transform="translate(47 ${10.4 - r * 0.12}) rotate(${r})" d="M0,-3 Q${-long * 0.55},-6.4 ${-long},-1.6 Q${-long * 0.6},3.6 0,3.4 Z" ${metal}/>`;
  const wing = feather(39, 9) + feather(32, -1) + feather(23, -12);
  const leaf = (x, y, r) => `<path transform="translate(${x} ${y}) rotate(${r})" d="M0,0 Q4,-5.4 11,-4.4 Q8,2 0,0 Z" ${metal}/>`;
  const spray = `<path d="M47,96 Q34,98.5 20,94" fill="none" stroke="${INK}" stroke-width="3.6"/><path d="M47,96 Q34,98.5 20,94" fill="none" stroke="url(#m)" stroke-width="1.8"/>${leaf(42, 95.4, 196)}${leaf(34, 96, 200)}${leaf(26, 95, 208)}${leaf(43, 97, 160)}${leaf(35, 97.4, 166)}`;
  const both = half => half + `<g transform="translate(100 0) scale(-1 1)">${half}</g>`;
  const side = `<path d="M3.5,38 Q-1,50 3.5,62 L9.5,56 L12,50 L9.5,44 Z" ${metal}/><circle cx="5.8" cy="50" r="2.9" fill="#fff" stroke="${INK}" stroke-width="1.1"/>`;
  const points = Array.from({ length: 16 }, (_, i) => { const r = i % 2 ? 4 : i % 4 ? 7 : 11, a = i * Math.PI / 8 - Math.PI / 2; return `${(50 + r * Math.cos(a)).toFixed(1)},${(8.4 + r * Math.sin(a) * 0.86).toFixed(1)}`; });
  return `<rect x="9.8" y="9.8" width="80.4" height="80.4" rx="3.4" fill="none" stroke="#ffe2dc" stroke-width="1.5" opacity="0.9"/>`
    + both(side) + both(spray) + `<path d="M50,89 L55.4,94.6 L50,100 L44.6,94.6 Z" fill="#fff" stroke="${INK}" stroke-width="1.3"/>`
    + both(wing) + `<path d="M${points.join(" L")} Z" fill="#fff" stroke="${INK}" stroke-width="1.4" stroke-linejoin="round"/><circle cx="50" cy="8.4" r="2.6" fill="#e8324f"/>`;
};
// And light falls from behind what is in it.
const rays = `<g fill="#ffa9a0" opacity="0.2">${Array.from({ length: 12 }, (_, i) => `<path d="M50,47 L${i % 2 ? 46 : 44},-14 L${i % 2 ? 54 : 56},-14 Z" transform="rotate(${i * 30 + 15} 50 47)"/>`).join("")}</g>`;

for (const [name, t] of Object.entries(TIERS)) {
  save("back_" + name, `<defs><radialGradient id="b" cx="0.5" cy="0.44" r="0.68"><stop offset="0" stop-color="${t.back}"/><stop offset="1" stop-color="#0b0806"/></radialGradient></defs>
<rect x="3" y="3" width="94" height="94" rx="7" fill="url(#b)"/>${t.laurels ? `<clipPath id="c"><rect x="3" y="3" width="94" height="94" rx="7"/></clipPath><g clip-path="url(#c)">${rays}</g>` : ""}
<g fill="#000" opacity="0.22"><circle cx="22" cy="24" r="9"/><circle cx="80" cy="74" r="12"/><circle cx="24" cy="78" r="6"/></g>`);

  const corner = (r) => `<g transform="rotate(${r} 50 50)"><path d="M2,20 L2,8 Q2,2 8,2 L20,2 L16,9 L11.5,11.5 L9,16 Z" fill="url(#m)" stroke="${INK}" stroke-width="1.3" stroke-linejoin="round"/><circle cx="7.6" cy="7.6" r="1.9" fill="${INK}" opacity="0.75"/><circle cx="7.1" cy="7.1" r="1" fill="#fff" opacity="0.5"/></g>`;
  let pips = "";
  for (let i = 0; i < t.pips; i++) {
    const x = 50 + (i - (t.pips - 1) / 2) * 11;
    pips += `<path d="M${x},88.5 L${x + 5},94 L${x},99.5 L${x - 5},94 Z" fill="url(#m)" stroke="${INK}" stroke-width="1.3"/>`;
  }
  save("frame_" + name, `<defs><linearGradient id="m" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${t.metal[0]}"/><stop offset="0.5" stop-color="${t.metal[1]}"/><stop offset="1" stop-color="${t.metal[2]}"/></linearGradient></defs>
<rect x="4" y="4" width="92" height="92" rx="7" fill="none" stroke="${INK}" stroke-width="7.5"/>
<rect x="4" y="4" width="92" height="92" rx="7" fill="none" stroke="#39332c" stroke-width="5"/>
<rect x="6.6" y="6.6" width="86.8" height="86.8" rx="5" fill="none" stroke="url(#m)" stroke-width="2.6"/>
<rect x="8.6" y="8.6" width="82.8" height="82.8" rx="4" fill="none" stroke="#000" stroke-width="1" opacity="0.6"/>
${[0, 90, 180, 270].map(corner).join("")}${pips}${t.crest ? crest(t.crest, t.gem) : ""}${t.laurels ? laurels() : ""}`);
}

// --- Weapons -----------------------------------------------------------------------------------------------------------

save("sword", `${halo(58, 40, 22, "#ff7a3c", 0.35)}
<g transform="rotate(45 50 50)">
<path d="M50,2 L56,12 L56,66 L44,66 L44,12 Z" fill="url(#steelV)" ${ink}/>
<path d="M50,3 L56,12 L56,66 L50,66 Z" fill="#2c333b" opacity="0.45"/>
<path d="M50,14 L50,60" stroke="#2a3038" stroke-width="2.2" opacity="0.8"/>
${shine("M46.2,14 L46.2,62", 1.3)}
<path d="M30,64 Q32,60 38,63 L62,63 Q68,60 70,64 Q69,72 62,70 L38,70 Q31,72 30,64 Z" fill="url(#gold)" ${ink}/>
<circle cx="50" cy="66.6" r="3.6" fill="url(#ruby)" stroke="${INK}" stroke-width="1.2"/>
<rect x="46.2" y="70" width="7.6" height="17" fill="#5a2c1a" ${ink}/>
<g stroke="#c08a52" stroke-width="1.4"><path d="M46.6,75 L53.4,72.4"/><path d="M46.6,80 L53.4,77.4"/><path d="M46.6,85 L53.4,82.4"/></g>
<circle cx="50" cy="91" r="5.4" fill="url(#gold)" ${ink}/>
</g>`);

save("staff", `${halo(69, 30, 24, "#8f5bff", 0.75)}
<g transform="rotate(38 50 50)">
<path d="M47,30 L53,30 L52.4,102 L47.6,102 Z" fill="url(#wood)" ${ink}/>
<g stroke="#d9a13c" stroke-width="3"><path d="M46.6,40 L53.4,40"/><path d="M46.8,45 L53.2,45"/><path d="M47,78 L53,78"/></g>
<path d="M47,34 Q34,28 34,13 Q35,4 41,0 Q38,10 41,17 Q44,24 50,26 Q56,24 59,17 Q62,10 59,0 Q65,4 66,13 Q66,28 53,34 Z" fill="url(#gold)" ${ink}/>
<circle cx="50" cy="11" r="10.5" fill="url(#amethyst)" ${ink}/>
<circle cx="46.4" cy="7.2" r="2.8" fill="#fff" opacity="0.85"/>
</g>
${sparks([[84, 48, 4], [44, 16, 4.5], [88, 14, 3]], "#d9c2ff")}`);

// --- Helmets -----------------------------------------------------------------------------------------------------------

save("helm", `<path d="M50,16 Q30,4 20,18 Q34,16 40,26 Z" fill="#b3202a" ${ink}/>
<path d="M50,14 Q74,2 84,24 Q86,40 78,52 Q80,30 58,22 Z" fill="url(#ruby)" ${ink}/>
<path d="M26,46 Q26,20 50,18 Q74,20 74,46 L72,72 Q62,84 50,87 Q38,84 28,72 Z" fill="url(#steel)" ${ink}/>
<path d="M50,18 Q74,20 74,46 L72,72 Q62,84 50,87 Z" fill="#20262d" opacity="0.38"/>
<path d="M30,47 L46,51 L46,57 L31,54 Z M70,47 L54,51 L54,57 L69,54 Z" fill="#0a0808"/>
<path d="M46.8,24 L53.2,24 L54,60 L50,68 L46,60 Z" fill="url(#gold)" ${ink}/>
<g fill="#12100e"><circle cx="38" cy="66" r="1.9"/><circle cx="37" cy="73" r="1.9"/><circle cx="43" cy="71" r="1.9"/><circle cx="43" cy="78" r="1.9"/><circle cx="62" cy="66" r="1.9"/><circle cx="63" cy="73" r="1.9"/><circle cx="57" cy="71" r="1.9"/><circle cx="57" cy="78" r="1.9"/></g>
${shine("M31,42 Q32,28 42,24", 1.8)}`);

save("hood", `${halo(50, 52, 24, "#5fb7ff", 0.35)}
<path d="M50,10 Q24,16 21,48 Q20,72 13,86 Q32,92 50,91 Q68,92 87,86 Q80,72 79,48 Q76,16 50,10 Z" fill="url(#robe)" ${ink}/>
<path d="M50,25 Q34,30 33,51 Q33,66 50,79 Q67,66 67,51 Q66,30 50,25 Z" fill="#07050c" ${ink}/>
<path d="M50,25 Q34,30 33,51 Q33,66 50,79 Q67,66 67,51 Q66,30 50,25 Z" fill="none" stroke="#e0b154" stroke-width="2.4"/>
<path d="M41,50 L47,53.5 L41.5,55 Z M59,50 L53,53.5 L58.5,55 Z" fill="#9fe0ff"/>
<path d="M41,50 L47,53.5 L41.5,55 Z M59,50 L53,53.5 L58.5,55 Z" fill="#9fe0ff" filter="url(#blur2)"/>
<path d="M50,13 L56,21 L50,31 L44,21 Z" fill="url(#sapphire)" ${ink}/>
<g fill="none" stroke="#1c0f30" stroke-width="1.8" opacity="0.8"><path d="M28,42 Q25,66 22,86"/><path d="M72,42 Q75,66 78,86"/><path d="M42,81 Q42,86 40,90"/><path d="M58,81 Q58,86 60,90"/></g>
${shine("M28,36 Q32,22 42,17", 1.8, 0.45)}`);

// --- Armour -----------------------------------------------------------------------------------------------------------

save("plate", `<path d="M12,30 Q12,16 30,17 L36,32 L30,44 Q14,44 12,30 Z M88,30 Q88,16 70,17 L64,32 L70,44 Q86,44 88,30 Z" fill="url(#steel)" ${ink}/>
<path d="M14,35 Q22,40 31,39 M86,35 Q78,40 69,39" fill="none" stroke="#d6a03d" stroke-width="2.4"/>
<path d="M32,15 Q40,24 50,24 Q60,24 68,15 L74,34 Q70,48 74,58 Q66,66 50,68 Q34,66 26,58 Q30,48 26,34 Z" fill="url(#steelV)" ${ink}/>
<path d="M50,24 Q60,24 68,15 L74,34 Q70,48 74,58 Q66,66 50,68 Z" fill="#1d242b" opacity="0.35"/>
<path d="M29,62 Q40,69 50,69 Q60,69 71,62 L73,74 Q62,81 50,81 Q38,81 27,74 Z" fill="url(#steel)" ${ink}/>
<path d="M28,75 Q40,82 50,82 Q60,82 72,75 L74,85 Q62,93 50,93 Q38,93 26,85 Z" fill="url(#steelV)" ${ink}/>
<path d="M50,26 L50,66" stroke="#2a3138" stroke-width="2" opacity="0.8"/>
<path d="M50,31 L58,40 L50,54 L42,40 Z" fill="url(#gold)" ${ink}/>
<path d="M50,35 L54,40 L50,48 L46,40 Z" fill="url(#ruby)"/>
${shine("M33,24 Q30,32 32,42", 1.8)}`);

save("leather", `<path d="M34,13 L20,24 L10,44 L22,52 L28,42 L26,88 Q50,95 74,88 L72,42 L78,52 L90,44 L80,24 L66,13 Q58,24 50,24 Q42,24 34,13 Z" fill="url(#hide)" ${ink}/>
<path d="M50,24 Q58,24 66,13 L80,24 L90,44 L78,52 L72,42 L74,88 Q62,92 50,92 Z" fill="#1c0e06" opacity="0.3"/>
<path d="M34,13 Q42,24 50,24 Q58,24 66,13 L73,18 Q64,36 50,38 Q36,36 27,18 Z" fill="url(#moss)" ${ink}/>
<path d="M50,38 L50,92" stroke="#2a160a" stroke-width="2"/>
<g stroke="#e4c48a" stroke-width="1.8" stroke-linecap="round"><path d="M45,45 L55,50 M55,45 L45,50"/><path d="M45,54 L55,59 M55,54 L45,59"/><path d="M45,63 L55,68 M55,63 L45,68"/></g>
<path d="M26,74 Q50,82 74,74 L74.4,81 Q50,89 25.6,81 Z" fill="#33200f" ${ink}/>
<rect x="44" y="76" width="12" height="10" rx="1.5" fill="url(#gold)" ${ink}/><rect x="47.4" y="79" width="5.2" height="4" fill="#33200f"/>
<g fill="none" stroke="#e4c48a" stroke-width="1.2" stroke-dasharray="3 2.4" opacity="0.8"><path d="M30,44 L29.4,71"/><path d="M70,44 L70.6,71"/></g>
${shine("M24,26 L15,42", 1.6, 0.4)}`);

// --- Gloves -----------------------------------------------------------------------------------------------------------

const hand = `M34,88 L31,60 Q22,52 17,43 Q15,36 21,35 Q26,36 32,45 L31,22 Q32,15 37,16 Q41,16 41,23 L43,42 L43,14 Q44,7 49,8 Q54,8 54,15 L54,42 L57,18 Q59,11 64,13 Q68,14 67,21 L65,45 L70,30 Q73,24 77,27 Q80,29 78,35 L71,60 L68,88 Z`;
save("gloves", `<g stroke="#ffd27a" stroke-width="3" stroke-linecap="round" opacity="0.9"><path d="M82,56 L95,50"/><path d="M80,67 L95,63"/><path d="M79,78 L92,77"/></g>
<path d="${hand}" fill="url(#hide)" ${ink}/>
<path d="M43,42 L43,48 M54,42 L54,48 M65,45 L64,50" stroke="${INK}" stroke-width="1.8" stroke-linecap="round"/>
<path d="M37,46 L64,48 L66,62 L36,62 Z" fill="url(#steel)" ${ink}/>
<g fill="${INK}"><circle cx="41" cy="54" r="1.7"/><circle cx="50.5" cy="54.6" r="1.7"/><circle cx="60" cy="55" r="1.7"/></g>
<path d="M31,72 L70,72 L69,94 L33,94 Z" fill="url(#iron)" ${ink}/>
<path d="M31.6,77 L69.8,77 M32.4,88 L69.4,88" stroke="#d6a03d" stroke-width="2.4"/>
${shine("M34.6,24 L35,42", 1.5, 0.5)}`);

save("wraps", `${halo(50, 55, 22, "#4fc0ff", 0.55)}
<path d="${hand}" fill="url(#robe)" ${ink}/>
<path d="M43,42 L43,48 M54,42 L54,48 M65,45 L64,50" stroke="${INK}" stroke-width="1.8" stroke-linecap="round"/>
<circle cx="51" cy="57" r="9.5" fill="#150a28" stroke="#e0b154" stroke-width="2.2"/>
<g fill="none" stroke="#a6ecff" stroke-width="2" stroke-linecap="round"><path d="M51,51 L51,63 M46,54 L51,57 L56,54"/></g>
<g fill="none" stroke="#7fdcff" stroke-width="4" stroke-linecap="round" filter="url(#blur2)" opacity="0.8"><path d="M51,51 L51,63 M46,54 L51,57 L56,54"/></g>
<path d="M31,74 L70,74 L74,95 L28,95 Z" fill="url(#robe)" ${ink}/>
<path d="M31,77 L70.4,77 M28.6,91 L73.4,91" stroke="#e0b154" stroke-width="2.6"/>
${sparks([[84, 48, 4], [20, 22, 4], [88, 68, 3]], "#bdf0ff")}`);

// --- Necklaces ----------------------------------------------------------------------------------------------------------

const chain = (c, d) => `<path d="${d}" fill="none" stroke="${INK}" stroke-width="6.4"/><path d="${d}" fill="none" stroke="${c}" stroke-width="3.6" stroke-dasharray="4.4 2.2"/>`;
save("amulet", `${halo(50, 66, 24, "#ff4a2a", 0.6)}
${chain("#e6b04a", "M16,12 Q18,40 44,49 M84,12 Q82,40 56,49")}
<path d="M50,42 L69,58 Q70,76 50,91 Q30,76 31,58 Z" fill="url(#gold)" ${ink}/>
<path d="M50,50 L62,61 Q62,73 50,83 Q38,73 38,61 Z" fill="url(#ruby)" ${ink}/>
<path d="M50,50 L54,62 L50,83 L46,62 Z" fill="#fff" opacity="0.2"/>
<path d="M41,61 L47,55" stroke="#fff" stroke-width="2.4" stroke-linecap="round" opacity="0.85"/>
<circle cx="50" cy="42.6" r="4.2" fill="url(#gold)" ${ink}/>`);

save("pendant", `${halo(50, 65, 24, "#4aa8ff", 0.55)}
${chain("#c6cfdd", "M16,12 Q18,36 43,45 M84,12 Q82,36 57,45")}
<path d="M62,45 A25,25 0 1 0 72,78 A20,20 0 1 1 62,45 Z" fill="url(#silver)" ${ink}/>
<path d="M58,56 L61.4,63.6 L69,67 L61.4,70.4 L58,78 L54.6,70.4 L47,67 L54.6,63.6 Z" fill="url(#sapphire)" ${ink}/>
<circle cx="56" cy="64.6" r="1.8" fill="#fff" opacity="0.9"/>
${shine("M31,72 Q28,60 37,50", 1.8, 0.8)}
<circle cx="50" cy="41.6" r="4" fill="url(#silver)" ${ink}/>`);

// --- Rings ----------------------------------------------------------------------------------------------------------------

const band = (fill, inner = "#1a130c") => `<ellipse cx="50" cy="64" rx="29" ry="27" fill="${fill}" ${ink}/><ellipse cx="50" cy="65.5" rx="20" ry="18.5" fill="${inner}" ${ink}/><path d="M31.5,72 A20,18.5 0 0 0 68.5,72 A24,22 0 0 1 31.5,72 Z" fill="#fff" opacity="0.28"/>`;
save("ring_blade", `${halo(50, 28, 20, "#ff4430", 0.5)}
${band("url(#gold)")}
<path d="M34,44 L27,27 L38,33 Z M66,44 L73,27 L62,33 Z" fill="url(#gold)" ${ink}/>
<path d="M50,9 L63,24 L57,42 L43,42 L37,24 Z" fill="url(#ruby)" ${ink}/>
<path d="M50,9 L55,25 L50,42 L45,25 Z" fill="#fff" opacity="0.24"/>
<path d="M41,24 L48,15" stroke="#fff" stroke-width="2.2" stroke-linecap="round" opacity="0.85"/>
${shine("M25,60 Q27,48 35,43", 1.8, 0.7)}`);

save("ring_sage", `${halo(50, 27, 20, "#a45cff", 0.6)}
${band("url(#silver)", "#14121c")}
<path d="M36,42 Q38,34 50,34 Q62,34 64,42 Z" fill="url(#silver)" ${ink}/>
<circle cx="50" cy="26" r="15" fill="url(#amethyst)" ${ink}/>
<path d="M50,14 L53,23 L62,26 L53,29 L50,38 L47,29 L38,26 L47,23 Z" fill="#fff" opacity="0.55"/>
<circle cx="50" cy="26" r="15" fill="none" stroke="#e8ecf5" stroke-width="2"/>
${shine("M25,60 Q27,48 35,43", 1.8, 0.8)}
${sparks([[78, 16, 4], [22, 22, 3.4]], "#e2ccff")}`);

save("ring_stone", `${halo(50, 28, 18, "#3fd070", 0.4)}
<ellipse cx="50" cy="64" rx="31" ry="28" fill="url(#iron)" ${ink}/><ellipse cx="50" cy="66" rx="19" ry="17" fill="#120f0c" ${ink}/>
<g fill="#15130f"><circle cx="26" cy="58" r="2"/><circle cx="74" cy="58" r="2"/><circle cx="27" cy="74" r="2"/><circle cx="73" cy="74" r="2"/><circle cx="37" cy="86" r="2"/><circle cx="63" cy="86" r="2"/></g>
<path d="M31,14 L69,14 L69,30 Q66,42 50,49 Q34,42 31,30 Z" fill="url(#iron)" ${ink}/>
<path d="M37,19 L63,19 L63,29 Q60,37 50,42 Q40,37 37,29 Z" fill="url(#emerald)" ${ink}/>
<path d="M50,19 L63,19 L63,29 Q60,37 50,42 Z" fill="#04200f" opacity="0.4"/>
<path d="M41,24 L47,23" stroke="#fff" stroke-width="2.4" stroke-linecap="round" opacity="0.8"/>`);

// --- Trinkets ----------------------------------------------------------------------------------------------------------------

save("chime", `${halo(50, 60, 26, "#6f8cff", 0.45)}
<path d="M42,20 Q42,9 50,9 Q58,9 58,20" fill="none" stroke="${INK}" stroke-width="7"/><path d="M42,20 Q42,9 50,9 Q58,9 58,20" fill="none" stroke="#c8923a" stroke-width="3.4"/>
<path d="M50,18 Q31,20 31,46 Q31,62 21,70 L79,70 Q69,62 69,46 Q69,20 50,18 Z" fill="url(#gold)" ${ink}/>
<path d="M50,18 Q69,20 69,46 Q69,62 79,70 L50,70 Z" fill="#3a2204" opacity="0.35"/>
<path d="M19,70 L81,70 L79,77 L21,77 Z" fill="url(#gold)" ${ink}/>
<circle cx="50" cy="82" r="6.4" fill="url(#iron)" ${ink}/>
<path d="M55,28 L40,49 L49,49 L43,66 L62,43 L52,43 Z" fill="#dfeaff" ${ink}/>
<path d="M55,28 L40,49 L49,49 L43,66 L62,43 L52,43 Z" fill="none" stroke="#8fb0ff" stroke-width="4" filter="url(#blur2)" opacity="0.9"/>
${shine("M36,50 Q36,30 44,25", 1.8, 0.7)}
<g fill="none" stroke="#a9c0ff" stroke-width="2.4" stroke-linecap="round" opacity="0.85"><path d="M13,54 Q9,62 13,70"/><path d="M87,54 Q91,62 87,70"/></g>`);

save("token", `<path d="M34,12 L44,12 L56,44 L46,46 Z" fill="#8c1f26" ${ink}/><path d="M66,12 L56,12 L44,44 L54,46 Z" fill="#b8323a" ${ink}/>
<circle cx="50" cy="62" r="28" fill="url(#gold)" ${ink}/><circle cx="50" cy="62" r="21.5" fill="#3a2410" ${ink}/>
<g><g transform="rotate(42 50 62)"><path d="M50,41 L52.8,46 L52.8,70 L47.2,70 L47.2,46 Z" fill="url(#steelV)" stroke="${INK}" stroke-width="1.4"/><rect x="42.6" y="69.4" width="14.8" height="3.6" rx="1.4" fill="url(#gold)" stroke="${INK}" stroke-width="1.2"/><rect x="48.2" y="73" width="3.6" height="8" fill="#6d3a1e" stroke="${INK}" stroke-width="1.2"/></g>
<g transform="rotate(-42 50 62)"><path d="M50,41 L52.8,46 L52.8,70 L47.2,70 L47.2,46 Z" fill="url(#steelV)" stroke="${INK}" stroke-width="1.4"/><rect x="42.6" y="69.4" width="14.8" height="3.6" rx="1.4" fill="url(#gold)" stroke="${INK}" stroke-width="1.2"/><rect x="48.2" y="73" width="3.6" height="8" fill="#6d3a1e" stroke="${INK}" stroke-width="1.2"/></g></g>
${shine("M25,58 Q27,44 38,38", 2, 0.75)}`);

save("glass", `${halo(50, 60, 22, "#ffb52e", 0.45)}
<path d="M29,20 L71,20 Q71,40 55,50 Q71,60 71,80 L29,80 Q29,60 45,50 Q29,40 29,20 Z" fill="#a9d4e8" fill-opacity="0.32" ${ink}/>
<path d="M34,30 L66,30 Q63,40 50,48 Q37,40 34,30 Z" fill="#ffc64a"/><path d="M33,79 Q36,66 50,62 Q64,66 67,79 Z" fill="#ffb52e"/><path d="M50,46 L50,64" stroke="#ffd77a" stroke-width="2.2"/>
<path d="M34,30 L66,30" stroke="#ffe6a6" stroke-width="1.8"/>
<rect x="21" y="10" width="58" height="10" rx="3" fill="url(#gold)" ${ink}/><rect x="21" y="80" width="58" height="10" rx="3" fill="url(#gold)" ${ink}/>
<g fill="url(#gold)" ${ink}><rect x="23.4" y="20" width="4.8" height="60"/><rect x="71.8" y="20" width="4.8" height="60"/></g>
${shine("M35,25 Q35,37 45,45", 1.9, 0.8)}${shine("M35,76 Q35,65 42,59", 1.6, 0.5)}`);

save("charm", `<path d="M50,8 Q30,20 34,34 M50,8 Q70,20 66,34" fill="none" stroke="${INK}" stroke-width="5"/><path d="M50,8 Q30,20 34,34 M50,8 Q70,20 66,34" fill="none" stroke="#9a5f34" stroke-width="2.4"/>
${[[-34, 50, 56], [34, 50, 56], [0, 50, 58]].map(([r, x, y]) => `<g transform="rotate(${r} ${x} ${y})"><path d="M46.4,38 Q40,36 42,30.6 Q46,27 50,32 Q54,27 58,30.6 Q60,36 53.6,38 L53.4,78 Q60,80 58,85.4 Q54,89 50,84 Q46,89 42,85.4 Q40,80 46.6,78 Z" fill="url(#bone)" ${ink}/><path d="M48,40 L48,76" stroke="#fff" stroke-width="1.4" opacity="0.55"/></g>`).join("")}
<path d="M37,50 L63,50 L63,62 L37,62 Z" fill="#7a2a24" ${ink}/><path d="M37,54 L63,54 M37,58 L63,58" stroke="#c4604e" stroke-width="1.5"/>
<circle cx="50" cy="56" r="4.6" fill="url(#emerald)" ${ink}/>`);

save("feather", `${halo(48, 52, 28, "#ff6a1e", 0.65)}
<path d="M80,10 Q44,14 30,44 Q22,62 25,78 Q46,78 62,60 Q80,40 80,10 Z" fill="url(#flame)" ${ink}/>
<path d="M80,10 Q80,40 62,60 Q46,78 25,78 L52,44 Z" fill="#c22a08" opacity="0.4"/>
<path d="M78,13 Q48,42 17,91" fill="none" stroke="${INK}" stroke-width="5" stroke-linecap="round"/><path d="M78,13 Q48,42 17,91" fill="none" stroke="#fff0b8" stroke-width="2.4" stroke-linecap="round"/>
<g fill="none" stroke="#8a2408" stroke-width="1.8" stroke-linecap="round"><path d="M60,32 L46,26"/><path d="M50,44 L34,42"/><path d="M40,57 L28,58"/><path d="M62,31 L75,34"/><path d="M52,43 L68,48"/><path d="M42,56 L56,63"/></g>
<path d="M30,44 L20,40 L30,52 Z M62,60 L70,66 L56,64 Z" fill="#ff8a1e" ${ink}/>
${sparks([[84, 60, 4], [20, 24, 4], [74, 78, 3.4]], "#ffd27a")}`);

save("candle", `${halo(50, 26, 24, "#ffc04a", 0.8)}
<path d="M50,6 Q63,22 58,32 Q55,39 50,39 Q45,39 42,32 Q37,22 50,6 Z" fill="url(#flame)" ${ink}/>
<path d="M50,19 Q55,27 53,32 Q52,35 50,35 Q48,35 47,32 Q45,27 50,19 Z" fill="#fffbe0"/>
<path d="M50,36 L50,46" stroke="${INK}" stroke-width="2.6"/>
<path d="M37,46 Q43,42 50,45 Q58,42 63,46 L63,76 L37,76 Z" fill="url(#bone)" ${ink}/>
<path d="M37,47 Q42,52 41,60 Q44,62 45,55 Q48,49 54,50 Q55,58 58,56 Q60,50 63,48 L63,46 Q58,42 50,45 Q43,42 37,46 Z" fill="#fffaf0"/>
<path d="M22,74 Q50,68 78,74 Q76,86 50,88 Q24,86 22,74 Z" fill="url(#gold)" ${ink}/>
<ellipse cx="50" cy="75" rx="21" ry="4" fill="#5a3a0e"/><rect x="37" y="66" width="26" height="9" fill="url(#bone)"/>
<path d="M78,76 Q92,72 90,82 Q88,90 74,84" fill="none" stroke="${INK}" stroke-width="6"/><path d="M78,76 Q92,72 90,82 Q88,90 74,84" fill="none" stroke="#d49a36" stroke-width="3"/>
${shine("M41,64 L41,73", 1.8, 0.6)}`);

save("coin", `${halo(50, 50, 30, "#ffbf3a", 0.45)}
<ellipse cx="53" cy="54" rx="36" ry="36" fill="#6d4512" ${ink}/>
<circle cx="50" cy="50" r="36" fill="url(#gold)" ${ink}/><circle cx="50" cy="50" r="28.5" fill="none" stroke="#7a5015" stroke-width="2.4"/><circle cx="50" cy="50" r="26.6" fill="#c98f2e"/>
<g fill="url(#emerald)" ${ink}><path d="M50,48 Q38,44 40,34 Q46,28 50,36 Q54,28 60,34 Q62,44 50,48 Z"/><path d="M50,48 Q38,44 40,34 Q46,28 50,36 Q54,28 60,34 Q62,44 50,48 Z" transform="rotate(90 50 50)"/><path d="M50,48 Q38,44 40,34 Q46,28 50,36 Q54,28 60,34 Q62,44 50,48 Z" transform="rotate(180 50 50)"/><path d="M50,48 Q38,44 40,34 Q46,28 50,36 Q54,28 60,34 Q62,44 50,48 Z" transform="rotate(270 50 50)"/></g>
${shine("M20,46 Q23,27 40,20", 2.6, 0.8)}`);

save("anklet", `<g ${ink}><path d="M52,60 Q60,30 94,12 Q92,26 84,33 Q91,33 88,41 Q82,48 76,48 Q80,52 74,57 Q66,62 52,66 Z" fill="url(#silver)"/></g>
<g fill="none" stroke="#5a6478" stroke-width="2" stroke-linecap="round"><path d="M84,33 Q70,38 62,50"/><path d="M76,48 Q68,50 61,57"/></g>
<ellipse cx="40" cy="66" rx="29" ry="20" fill="url(#gold)" ${ink}/><ellipse cx="40" cy="62.6" rx="22" ry="13" fill="#1a120a" ${ink}/>
<path d="M19,66 A22,13 0 0 0 61,66 A25,17 0 0 1 19,66 Z" fill="#fff" opacity="0.3"/>
<circle cx="40" cy="80.6" r="5" fill="url(#emerald)" ${ink}/><circle cx="24" cy="76" r="2.6" fill="url(#emerald)" stroke="${INK}" stroke-width="1.2"/><circle cx="56" cy="76" r="2.6" fill="url(#emerald)" stroke="${INK}" stroke-width="1.2"/>
<g stroke="#c9f0d0" stroke-width="2.6" stroke-linecap="round" opacity="0.85"><path d="M8,30 L30,30"/><path d="M16,39 L36,39"/><path d="M10,21 L22,21"/></g>`);

// --- Forged items: what each is made of can still be recognised in it ---------------------------------------------------------

const bolt = (x, y, s, r = 0) => `<g transform="translate(${x} ${y}) rotate(${r}) scale(${s})"><path d="M4,-20 L-9,2 L-1,2 L-6,20 L10,-5 L2,-5 Z" fill="none" stroke="#7fb2ff" stroke-width="6" stroke-linejoin="round" filter="url(#blur2)" opacity="0.9"/><path d="M4,-20 L-9,2 L-1,2 L-6,20 L10,-5 L2,-5 Z" fill="#eef6ff" stroke="${INK}" stroke-width="${1.6 / s}" stroke-linejoin="round"/></g>`;
const star = (x, y, r, fill = "url(#sapphire)") => `<path d="${Array.from({ length: 10 }, (_, i) => {
  const a = -Math.PI / 2 + i * Math.PI / 5, d = i % 2 ? r * 0.44 : r;
  return `${i ? "L" : "M"}${(x + Math.cos(a) * d).toFixed(1)},${(y + Math.sin(a) * d).toFixed(1)}`;
}).join(" ")} Z" fill="${fill}" ${ink}/>`;

// --- Forged, tier 1: two simple things made one -----------------------------------------------------------------------------

save("tempered_sabre", `${halo(58, 40, 20, "#ff9a5a", 0.4)}
<g transform="rotate(40 50 50)">
<path d="M46,64 Q43,34 53,0 Q63,22 58,64 Z" fill="url(#steelV)" ${ink}/>
<path d="M53,0 Q63,22 58,64 L52,64 Q56,30 53,0 Z" fill="#2c333b" opacity="0.4"/>
<path d="M49,58 Q48,34 53,14" fill="none" stroke="#e8b06a" stroke-width="1.8" opacity="0.9"/>
${shine("M47.6,58 Q46.6,38 51,18", 1.2)}
<path d="M34,62 Q50,58 70,63 Q76,72 66,86 L60,84 Q66,76 63,70 L36,70 Z" fill="url(#gold)" ${ink}/>
<path d="M52,60 L57,66 L52,72 L47,66 Z" fill="url(#ruby)" stroke="${INK}" stroke-width="1.3"/>
<rect x="47.6" y="71" width="8" height="17" fill="#5a2c1a" ${ink}/>
<g stroke="#c08a52" stroke-width="1.4"><path d="M48,76 L55.2,73.4"/><path d="M48,81 L55.2,78.4"/><path d="M48,86 L55.2,83.4"/></g>
<circle cx="51.6" cy="91" r="4.8" fill="url(#gold)" ${ink}/>
</g>`);

save("bound_staff", `${halo(67, 32, 21, "#8f5bff", 0.6)}
<g transform="rotate(38 50 50)">
<path d="M47,26 L53,26 L52.4,102 L47.6,102 Z" fill="url(#wood)" ${ink}/>
<g fill="none" stroke="${INK}" stroke-width="6"><path d="M45.6,46 L54.4,42 M45.6,53 L54.4,49 M45.6,60 L54.4,56"/></g><g fill="none" stroke="#c6cfdd" stroke-width="3.4"><path d="M45.8,46 L54.2,42 M45.8,53 L54.2,49 M45.8,60 L54.2,56"/></g>
<path d="M38,30 Q34,14 43,4 L46,10 Q42,18 46,26 Z M62,30 Q66,14 57,4 L54,10 Q58,18 54,26 Z" fill="url(#wood)" ${ink}/>
<path d="M37,27 L63,27 L60,35 L40,35 Z" fill="url(#silver)" ${ink}/>
<path d="M50,3 L58,14 L50,27 L42,14 Z" fill="url(#amethyst)" ${ink}/><path d="M50,3 L52,14 L50,27 L47,14 Z" fill="#fff" opacity="0.35"/>
</g>
${sparks([[86, 46, 3.6], [48, 16, 3.6]], "#d9c2ff")}`);

save("lined_helm", `<path d="M24,40 Q20,66 12,88 Q30,94 50,92 Q70,94 88,88 Q80,66 76,40 Z" fill="url(#robe)" ${ink}/>
<g fill="none" stroke="#1c0f30" stroke-width="1.8" opacity="0.8"><path d="M25,60 Q23,76 20,89"/><path d="M75,60 Q77,76 80,89"/></g>
<path d="M25,46 Q25,17 50,14 Q75,17 75,46 L73,68 Q63,80 50,83 Q37,80 27,68 Z" fill="url(#steel)" ${ink}/>
<path d="M50,14 Q75,17 75,46 L73,68 Q63,80 50,83 Z" fill="#20262d" opacity="0.38"/>
<path d="M50,37 Q36,40 35,52 Q36,66 50,74 Q64,66 65,52 Q64,40 50,37 Z" fill="#08060c" stroke="#8a63c4" stroke-width="3.4"/>
<path d="M41,52 L47.4,55 L42,57 Z M59,52 L52.6,55 L58,57 Z" fill="#cfd8e6"/>
<path d="M46.6,12 L53.4,12 L54.4,34 L50,39 L45.6,34 Z" fill="url(#gold)" ${ink}/>
<g fill="url(#gold)" stroke="${INK}" stroke-width="1.1"><circle cx="31" cy="42" r="2.4"/><circle cx="69" cy="42" r="2.4"/><circle cx="33" cy="64" r="2.4"/><circle cx="67" cy="64" r="2.4"/></g>
${shine("M30,38 Q32,25 41,20", 1.8)}`);

const coat = `M34,13 L20,24 L10,44 L22,52 L28,42 L26,88 Q50,95 74,88 L72,42 L78,52 L90,44 L80,24 L66,13 Q58,24 50,24 Q42,24 34,13 Z`;
save("studded_coat", `<path d="${coat}" fill="url(#hide)" ${ink}/>
<path d="M50,24 Q58,24 66,13 L80,24 L90,44 L78,52 L72,42 L74,88 Q62,92 50,92 Z" fill="#1c0e06" opacity="0.3"/>
<path d="M32,16 Q41,26 50,26 Q59,26 68,16 L72,36 Q66,52 50,58 Q34,52 28,36 Z" fill="url(#steelV)" ${ink}/>
<path d="M50,26 Q59,26 68,16 L72,36 Q66,52 50,58 Z" fill="#1d242b" opacity="0.35"/>
<g fill="url(#steel)" stroke="${INK}" stroke-width="1.1"><circle cx="35" cy="64" r="2.8"/><circle cx="45" cy="67" r="2.8"/><circle cx="55" cy="67" r="2.8"/><circle cx="65" cy="64" r="2.8"/><circle cx="18" cy="42" r="2.4"/><circle cx="82" cy="42" r="2.4"/></g>
<path d="M26,73 Q50,81 74,73 L74.4,81 Q50,89 25.6,81 Z" fill="#33200f" ${ink}/><rect x="44" y="75.4" width="12" height="10" rx="1.5" fill="url(#iron)" ${ink}/>
<path d="M50,28 L50,56" stroke="#2a3138" stroke-width="1.8"/>
${shine("M34,24 Q31,32 35,41", 1.6, 0.7)}`);

save("corded_grips", `<path d="${hand}" fill="url(#hide)" ${ink}/>
<path d="M43,42 L43,48 M54,42 L54,48 M65,45 L64,50" stroke="${INK}" stroke-width="1.8" stroke-linecap="round"/>
<g fill="none" stroke-linecap="round"><path d="M33,50 L68,62 M32.6,62 L69,50 M33,70 L70,72" stroke="${INK}" stroke-width="7"/><path d="M33,50 L68,62 M32.6,62 L69,50 M33,70 L70,72" stroke="#7a55b4" stroke-width="4.4"/><path d="M34,49.4 L67,60.8 M33.6,61 L68,49.4" stroke="#c8a8f0" stroke-width="1.2" opacity="0.8"/></g>
<circle cx="50.6" cy="56" r="5.4" fill="url(#iron)" ${ink}/>
<path d="M31,76 L70,76 L70,94 L32,94 Z" fill="url(#iron)" ${ink}/><path d="M31.6,81 L69.8,81 M32,89 L69.8,89" stroke="#7a55b4" stroke-width="2.6"/>
${shine("M34.6,24 L35,42", 1.5, 0.5)}`);

save("twin_locket", `${halo(34, 64, 18, "#ff4a2a", 0.45)}${halo(66, 64, 18, "#4aa8ff", 0.5)}
${chain("#c8a060", "M18,8 Q22,32 48,42 M82,8 Q78,32 52,42")}
<path d="M48,44 L48,88 Q24,82 24,62 Q26,48 48,44 Z" fill="url(#gold)" ${ink}/><path d="M52,44 L52,88 Q76,82 76,62 Q74,48 52,44 Z" fill="url(#silver)" ${ink}/>
<path d="M43,52 L43,79 Q31,74 31,62 Q32,55 43,52 Z" fill="url(#ruby)" stroke="${INK}" stroke-width="1.6"/><path d="M57,52 L57,79 Q69,74 69,62 Q68,55 57,52 Z" fill="url(#sapphire)" stroke="${INK}" stroke-width="1.6"/>
<path d="M35,60 L39,56 M61,60 L65,58" stroke="#fff" stroke-width="2" stroke-linecap="round" opacity="0.85"/>
<g fill="url(#gold)" stroke="${INK}" stroke-width="1.2"><rect x="46" y="54" width="8" height="5" rx="1.4"/><rect x="46" y="73" width="8" height="5" rx="1.4"/></g>
<circle cx="50" cy="41" r="4.6" fill="url(#gold)" ${ink}/>`);

// A band twisted from two metals.
const braid = `<ellipse cx="50" cy="64" rx="29" ry="26" fill="none" stroke="${INK}" stroke-width="14"/><ellipse cx="50" cy="64" rx="29" ry="26" fill="none" stroke="url(#gold)" stroke-width="10"/><ellipse cx="50" cy="64" rx="29" ry="26" fill="none" stroke="#5d646c" stroke-width="10" stroke-dasharray="8.6 8.6"/><ellipse cx="50" cy="64" rx="29" ry="26" fill="none" stroke="${INK}" stroke-width="10" stroke-dasharray="1.4 7.2" stroke-dashoffset="0.7" opacity="0.7"/><ellipse cx="50" cy="62" rx="31" ry="27.6" fill="none" stroke="#fff" stroke-width="1.6" stroke-dasharray="4 13.2" opacity="0.55"/>`;
save("braided_ring", `${halo(50, 30, 16, "#ff8a4a", 0.4)}
${braid}
<path d="M34,22 L66,22 L63,40 Q50,47 37,40 Z" fill="url(#iron)" ${ink}/>
<path d="M48.6,25 L48.6,40 Q42,40 40,36 L38,25 Z" fill="url(#emerald)" stroke="${INK}" stroke-width="1.5"/><path d="M51.4,25 L51.4,40 Q58,40 60,36 L62,25 Z" fill="url(#ruby)" stroke="${INK}" stroke-width="1.5"/>
<path d="M41,28 L45,27.6 M54.6,28 L58,27.6" stroke="#fff" stroke-width="1.8" stroke-linecap="round" opacity="0.8"/>`);

// --- Forged, tier 2: with a trinket set in ------------------------------------------------------------------------------------

save("thunder_falchion", `${halo(60, 36, 24, "#5f8dff", 0.6)}
<g transform="rotate(42 50 50)">
<path d="M45,64 L43,24 Q44,8 54,-2 Q56,10 64,20 Q66,42 57,64 Z" fill="url(#steelV)" ${ink}/>
<path d="M54,-2 Q56,10 64,20 Q66,42 57,64 L52,64 Q58,36 54,-2 Z" fill="#1c3a6b" opacity="0.45"/>
${shine("M46.6,60 L45.4,26", 1.3)}
<path d="M55,12 L49,30 L55,34 L50,54" fill="none" stroke="#7fb2ff" stroke-width="5" stroke-linejoin="round" filter="url(#blur2)"/><path d="M55,12 L49,30 L55,34 L50,54" fill="none" stroke="#eef6ff" stroke-width="2" stroke-linejoin="round" stroke-linecap="round"/>
<path d="M32,62 Q50,57 70,62 L72,70 Q50,66 30,71 Z" fill="url(#gold)" ${ink}/>
<path d="M44,61 Q44,55 51,55 Q58,55 58,61 L60,71 L42,71 Z" fill="url(#gold)" ${ink}/><circle cx="51" cy="73" r="2.8" fill="url(#iron)" stroke="${INK}" stroke-width="1.2"/>
<rect x="47" y="75" width="8" height="14" fill="#3a2a55" ${ink}/><g stroke="#9fb6e8" stroke-width="1.4"><path d="M47.4,80 L54.6,77.4"/><path d="M47.4,86 L54.6,83.4"/></g>
<circle cx="51" cy="92" r="4.8" fill="url(#gold)" ${ink}/>
</g>
${bolt(80, 66, 0.7, 14)}`);

save("sundial_staff", `${halo(64, 34, 25, "#ffc04a", 0.6)}
<g transform="rotate(38 50 50)">
<path d="M47,30 L53,30 L52.4,102 L47.6,102 Z" fill="url(#wood)" ${ink}/>
<g stroke="#c6cfdd" stroke-width="3"><path d="M46.6,46 L53.4,43"/><path d="M46.8,52 L53.2,49"/><path d="M47,80 L53,80"/></g>
<circle cx="50" cy="12" r="22" fill="url(#gold)" ${ink}/><circle cx="50" cy="12" r="16.6" fill="#f3dfae" stroke="#7a5015" stroke-width="2"/>
<g stroke="#6d4512" stroke-width="2" stroke-linecap="round">${Array.from({ length: 12 }, (_, i) => { const a = i * Math.PI / 6, c = Math.cos(a), s = Math.sin(a); return `<path d="M${(50 + c * 12.4).toFixed(1)},${(12 + s * 12.4).toFixed(1)} L${(50 + c * 14.8).toFixed(1)},${(12 + s * 14.8).toFixed(1)}"/>`; }).join("")}</g>
<path d="M50,12 L62,17 L58,22 Z" fill="#5a3a0e" opacity="0.55"/><path d="M50,16 L50,-3 L58,14 Z" fill="url(#steelV)" stroke="${INK}" stroke-width="1.5" stroke-linejoin="round"/>
<path d="M39,33 L61,33 L57,40 L43,40 Z" fill="url(#gold)" ${ink}/><circle cx="50" cy="36" r="3" fill="url(#amethyst)" stroke="${INK}" stroke-width="1.2"/>
</g>
${sparks([[88, 56, 4], [34, 20, 4]], "#ffe3a0")}`);

save("boneset_helm", `${halo(50, 40, 22, "#49d987", 0.25)}
<path d="M24,44 Q18,30 8,22 Q20,18 33,28 Z M76,44 Q82,30 92,22 Q80,18 67,28 Z" fill="url(#bone)" ${ink}/>
<path d="M25,46 Q25,18 50,15 Q75,18 75,46 L73,71 Q63,83 50,87 Q37,83 27,71 Z" fill="url(#steel)" ${ink}/>
<path d="M50,15 Q75,18 75,46 L73,71 Q63,83 50,87 Z" fill="#20262d" opacity="0.38"/>
<path d="M46,10 L54,10 L55,36 L50,41 L45,36 Z" fill="url(#bone)" ${ink}/><path d="M50,13 L50,34" stroke="#8a7a55" stroke-width="1.4"/>
<path d="M29,46 L46,50 L46,56 L31,54 Z M71,46 L54,50 L54,56 L69,54 Z" fill="#0a0808"/>
<path d="M27,58 L44,62 L46,80 L42,83 Q33,79 28,71 Z M73,58 L56,62 L54,80 L58,83 Q67,79 72,71 Z" fill="url(#bone)" ${ink}/>
<g stroke="#6f6040" stroke-width="1.6" stroke-linecap="round"><path d="M34,65 L35,76 M40,66.6 L41,79 M66,65 L65,76 M60,66.6 L59,79"/></g>
<circle cx="50" cy="43" r="3.6" fill="url(#emerald)" stroke="${INK}" stroke-width="1.3"/>
${shine("M30,40 Q32,28 41,22", 1.7)}`);

const flameAt = (x, y, s) => `<g transform="translate(${x} ${y}) scale(${s})"><path d="M0,-14 Q8,-4 5,3 Q3,7 0,7 Q-3,7 -5,3 Q-8,-4 0,-14 Z" fill="url(#flame)" stroke="${INK}" stroke-width="${1.6 / s}" stroke-linejoin="round"/><path d="M0,-6 Q3,-1 2,3 Q1,5 0,5 Q-1,5 -2,3 Q-3,-1 0,-6 Z" fill="#fffbe0"/></g>`;
const taper = (x, y, h) => `<rect x="${x - 4}" y="${y - h}" width="8" height="${h}" fill="url(#bone)" ${ink}/>${flameAt(x, y - h - 7, 0.8)}`;
save("votive_cowl", `${halo(18, 48, 15, "#ffc04a", 0.7)}${halo(82, 48, 15, "#ffc04a", 0.7)}
<path d="M50,8 Q26,14 24,46 Q23,72 15,87 Q32,93 50,92 Q68,93 85,87 Q77,72 76,46 Q74,14 50,8 Z" fill="url(#robe)" ${ink}/>
<path d="M50,8 Q74,14 76,46 Q77,72 85,87 Q68,93 50,92 Z" fill="#120a22" opacity="0.3"/>
<path d="M50,25 Q35,30 34,50 Q34,65 50,78 Q66,65 66,50 Q65,30 50,25 Z" fill="#08060a" stroke="#c6cfdd" stroke-width="3"/>
<path d="M41,50 L47,53.4 L41.6,55.4 Z M59,50 L53,53.4 L58.4,55.4 Z" fill="#ffe0a0"/>
<path d="M45,10 L55,10 L56,22 L50,27 L44,22 Z" fill="url(#steel)" ${ink}/>
${taper(17, 78, 20)}${taper(83, 78, 20)}
<path d="M7,78 L27,78 L24,84 L10,84 Z M73,78 L93,78 L90,84 L76,84 Z" fill="url(#gold)" ${ink}/>`);

save("votive_mail", `${halo(50, 46, 24, "#ffb52e", 0.4)}
<path d="${coat}" fill="url(#iron)" ${ink}/>
<g fill="none" stroke="#a9b1b9" stroke-width="1.3" opacity="0.75">${[60, 66, 72, 80, 86].map((y, j) => Array.from({ length: 8 }, (_, i) => `<path d="M${30 + i * 5.4 + (j % 2) * 2.7 - 2.6},${y} a2.6,2.6 0 0 0 5.2,0"/>`).join("")).join("")}</g>
<path d="M32,16 Q41,26 50,26 Q59,26 68,16 L74,34 Q70,48 72,56 Q62,62 50,62 Q38,62 28,56 Q30,48 26,34 Z" fill="url(#steelV)" ${ink}/>
<path d="M50,26 Q59,26 68,16 L74,34 Q70,48 72,56 Q62,62 50,62 Z" fill="#1d242b" opacity="0.32"/>
<path d="M40,44 L60,44 L60,56 L40,56 Z" fill="#3a2410" opacity="0"/>
<path d="M37,54 Q50,59 63,54 L61,60 Q50,64 39,60 Z" fill="url(#gold)" ${ink}/><rect x="45.6" y="42" width="8.8" height="14" fill="url(#bone)" ${ink}/>${flameAt(50, 34.6, 0.95)}
<path d="M26,72 Q50,80 74,72 L74.4,79 Q50,87 25.6,79 Z" fill="#33200f" ${ink}/><rect x="44.6" y="74.4" width="10.8" height="9" rx="1.5" fill="url(#gold)" ${ink}/>
${shine("M33,24 Q30,32 33,42", 1.7)}`);

const feathers = `<path d="M0,0 Q-6,-15 -21,-20 Q-20,-12 -15,-9 Q-22,-8 -23,-2 Q-17,2 -13,2 Q-17,5 -15,10 Q-7,12 0,8 Z" fill="url(#silver)" ${ink}/><g fill="none" stroke="#56707c" stroke-width="1.5" stroke-linecap="round"><path d="M-15,-9 Q-8,-6 -4,-1"/><path d="M-13,2 Q-8,2 -5,4"/></g>`;
save("courier_coat", `<path d="${coat}" fill="url(#hide)" ${ink}/>
<path d="M50,24 Q58,24 66,13 L80,24 L90,44 L78,52 L72,42 L74,88 Q62,92 50,92 Z" fill="#1c0e06" opacity="0.3"/>
<path d="M34,13 Q42,24 50,24 Q58,24 66,13 L72,18 Q63,34 50,36 Q37,34 28,18 Z" fill="url(#steelV)" ${ink}/>
<path d="M50,36 L50,92" stroke="#2a160a" stroke-width="2"/>
<path d="M29,30 L70,74 L64,79 L26,38 Z" fill="#4a2c14" ${ink}/><path d="M31,34 L66,72" stroke="#e4c48a" stroke-width="1.2" stroke-dasharray="3 2.4"/>
<path d="M54,64 L78,62 L80,84 L56,87 Z" fill="url(#hide)" ${ink}/><path d="M54,64 L78,62 L79,70 L67,77 L55,72 Z" fill="#5e3a1c" ${ink}/><circle cx="67" cy="75" r="3.2" fill="url(#emerald)" stroke="${INK}" stroke-width="1.2"/>
<g transform="translate(28 28)">${feathers}</g><g transform="translate(72 28) scale(-1 1)">${feathers}</g>
<g stroke="#c9f0d0" stroke-width="2.4" stroke-linecap="round" opacity="0.8"><path d="M6,62 L20,62"/><path d="M4,71 L18,71"/><path d="M9,80 L20,80"/></g>`);

save("duelling_gauntlets", `<g transform="rotate(40 50 54)"><path d="M50,-4 L54,5 L54,64 L46,64 L46,5 Z" fill="url(#steelV)" ${ink}/><path d="M50,2 L50,60" stroke="#fff" stroke-width="1" opacity="0.6"/></g>
<path d="${hand}" fill="url(#hide)" ${ink}/>
<path d="M43,42 L43,48 M54,42 L54,48 M65,45 L64,50" stroke="${INK}" stroke-width="1.8" stroke-linecap="round"/>
<g fill="url(#steel)" stroke="${INK}" stroke-width="1.4" stroke-linejoin="round"><path d="M32,28 L41.4,30 L42,38 L33,37 Z"/><path d="M43.4,20 L54,20 L54,30 L43.4,30 Z"/><path d="M56,24 L66.6,26 L65.8,35 L55,33 Z"/></g>
<path d="M35,45 L66,47 L68,64 L34,64 Z" fill="url(#steelV)" ${ink}/>
<circle cx="51" cy="55" r="7.6" fill="url(#gold)" ${ink}/><g transform="translate(51 55)" stroke="${INK}" stroke-width="2" stroke-linecap="round"><path d="M-3.4,-3.4 L3.4,3.4 M3.4,-3.4 L-3.4,3.4"/></g>
<path d="M30,72 L71,72 L74,95 L28,95 Z" fill="#8c1f26" ${ink}/><path d="M30,76 L71.6,76 M28.4,90.6 L73.4,90.6" stroke="#e0b154" stroke-width="2.8"/>
${shine("M46.4,11 L46.4,18", 1.5, 0.6)}`);

save("ember_locket", `${halo(50, 62, 27, "#ff6a1e", 0.65)}
${chain("#e6b04a", "M16,8 Q20,32 45,40 M84,8 Q80,32 55,40")}
<ellipse cx="50" cy="65" rx="27" ry="27" fill="url(#gold)" ${ink}/><ellipse cx="50" cy="65" rx="20.6" ry="20.6" fill="#2a0d08" ${ink}/>
<path d="M63,48 Q46,50 40,64 Q36,74 38,82 Q50,81 58,71 Q65,61 63,48 Z" fill="url(#flame)" stroke="${INK}" stroke-width="1.6" stroke-linejoin="round"/>
<path d="M62,50 Q50,62 36,85" fill="none" stroke="#fff0b8" stroke-width="2" stroke-linecap="round"/><g fill="none" stroke="#8a2408" stroke-width="1.5" stroke-linecap="round"><path d="M54,60 L46,58"/><path d="M48,68 L41,68"/><path d="M54,60 L60,63"/><path d="M48,68 L55,72"/></g>
<g><path d="M24,54 L30,58 L24,63 L18,58 Z" fill="url(#ruby)" ${ink}/><path d="M76,54 L82,58 L76,63 L70,58 Z" fill="url(#sapphire)" ${ink}/></g>
<circle cx="50" cy="38" r="4.6" fill="url(#gold)" ${ink}/>
${shine("M27,72 Q24,56 35,46", 1.8, 0.7)}
${sparks([[84, 84, 3.8], [18, 82, 3.4]], "#ffd27a")}`);

save("gilded_ring", `${halo(50, 28, 22, "#ffbf3a", 0.5)}
${braid}
<path d="M33,36 L67,36 L62,48 L38,48 Z" fill="url(#gold)" ${ink}/>
<circle cx="50" cy="27" r="18" fill="url(#gold)" ${ink}/><circle cx="50" cy="27" r="13" fill="#c98f2e" stroke="#7a5015" stroke-width="1.8"/>
<g fill="url(#emerald)" stroke="${INK}" stroke-width="1.2">${[0, 90, 180, 270].map((r) => `<path d="M50,26 Q43.4,24 44.6,18 Q48,15 50,19.4 Q52,15 55.4,18 Q56.6,24 50,26 Z" transform="rotate(${r} 50 27)"/>`).join("")}</g>
${shine("M35.6,24 Q37,15 45,11.6", 1.9, 0.8)}`);

// --- Forged, tier 3 -----------------------------------------------------------------------------------------------------------

save("tempest_blade", `${halo(60, 36, 26, "#4f8dff", 0.8)}
<g transform="rotate(45 50 50)">
<path d="M50,-3 L57,8 L55,20 L59,26 L56,40 L59,48 L56.6,64 L43.4,64 L41,48 L44,40 L41,26 L45,20 L43,8 Z" fill="url(#steelV)" ${ink}/>
<path d="M50,-2 L57,8 L55,20 L59,26 L56,40 L59,48 L56.6,64 L50,64 Z" fill="#1c3a6b" opacity="0.5"/>
<path d="M50,8 L47,22 L53,30 L47,42 L52,50 L50,61" fill="none" stroke="#6fb0ff" stroke-width="6" stroke-linejoin="round" filter="url(#blur2)"/>
<path d="M50,8 L47,22 L53,30 L47,42 L52,50 L50,61" fill="none" stroke="#f2f9ff" stroke-width="2.4" stroke-linejoin="round" stroke-linecap="round"/>
<path d="M22,54 Q28,62 38,61 L62,61 Q72,62 78,54 Q80,68 64,71 L36,71 Q20,68 22,54 Z" fill="url(#gold)" ${ink}/>
<circle cx="50" cy="66" r="4.6" fill="url(#sapphire)" stroke="${INK}" stroke-width="1.4"/>
<rect x="46" y="71" width="8" height="17" fill="#22355c" ${ink}/>
<g stroke="#9fc0ee" stroke-width="1.4"><path d="M46.4,76 L53.6,73.4"/><path d="M46.4,81 L53.6,78.4"/><path d="M46.4,86 L53.6,83.4"/></g>
<path d="M50,87 L56,93 L50,100 L44,93 Z" fill="url(#sapphire)" ${ink}/>
</g>
${bolt(24, 30, 0.85, -14)}${bolt(78, 68, 0.75, 16)}`);

save("staff_hours", `${halo(62, 36, 26, "#ffb52e", 0.7)}
<g transform="translate(-1 9) scale(0.9) rotate(38 50 50)">
<path d="M47,40 L53,40 L52.4,104 L47.6,104 Z" fill="url(#wood)" ${ink}/>
<g stroke="#e9b850" stroke-width="3"><path d="M46.8,50 L53.2,50"/><path d="M47,55 L53,55"/><path d="M47.2,84 L52.8,84"/></g>
<path d="M50,44 Q29,40 29,18 Q29,4 36,-4 Q35,8 38,16 M50,44 Q71,40 71,18 Q71,4 64,-4 Q65,8 62,16" fill="none" stroke="${INK}" stroke-width="7.6" stroke-linecap="round"/>
<path d="M50,44 Q29,40 29,18 Q29,4 36,-4 Q35,8 38,16 M50,44 Q71,40 71,18 Q71,4 64,-4 Q65,8 62,16" fill="none" stroke="#dfa53d" stroke-width="4" stroke-linecap="round"/>
<path d="M39,0 L61,0 Q61,11 53,16 Q61,21 61,32 L39,32 Q39,21 47,16 Q39,11 39,0 Z" fill="#c8ecff" fill-opacity="0.55" ${ink}/>
<path d="M42,6 L58,6 Q57,11 50,15.4 Q43,11 42,6 Z" fill="#ffc64a"/><path d="M41.6,31 Q43,24 50,22 Q57,24 58.4,31 Z" fill="#ffb52e"/><path d="M50,14 L50,24" stroke="#ffe08a" stroke-width="1.8"/>
<rect x="35.6" y="-5" width="28.8" height="6" rx="2" fill="url(#gold)" ${ink}/><rect x="35.6" y="31" width="28.8" height="6" rx="2" fill="url(#gold)" ${ink}/>
</g>
<g fill="none" stroke="#ffe3a0" stroke-width="2" stroke-linecap="round" opacity="0.85"><path d="M25,24 A24,24 0 0 1 40,10"/><path d="M89,52 A28,28 0 0 1 76,66"/></g>
${sparks([[20, 34, 4], [86, 74, 4], [46, 8, 3]], "#ffe3a0")}`);

const spike = (x, y, r, h) => `<path d="M${x - 5.4},${y} Q${x - 5},${y - h * 0.55} ${x + r},${y - h} Q${x + 6},${y - h * 0.45} ${x + 5.4},${y} Z" fill="url(#bone)" ${ink}/>`;
save("crown_bone", `${halo(50, 34, 26, "#49d987", 0.4)}
${spike(26, 42, -7, 25)}${spike(74, 42, 7, 25)}${spike(37, 38, -3, 29)}${spike(63, 38, 3, 29)}${spike(50, 37, 0, 34)}
<path d="M24,50 Q26,38 50,36 Q74,38 76,50 L73,74 Q63,85 50,88 Q37,85 27,74 Z" fill="url(#steel)" ${ink}/>
<path d="M50,36 Q74,38 76,50 L73,74 Q63,85 50,88 Z" fill="#20262d" opacity="0.4"/>
<path d="M21,40 Q50,30 79,40 L78,52 Q50,42 22,52 Z" fill="url(#bone)" ${ink}/>
<g fill="url(#emerald)" stroke="${INK}" stroke-width="1.4"><circle cx="50" cy="41.6" r="5"/><circle cx="33" cy="43.6" r="3"/><circle cx="67" cy="43.6" r="3"/></g>
<path d="M31,55 L46,58 L45,65 L32,62 Z M69,55 L54,58 L55,65 L68,62 Z" fill="#08110c"/>
<path d="M35,59.5 L43,61 M65,59.5 L57,61" stroke="#6dffb0" stroke-width="2.4" stroke-linecap="round"/><path d="M35,59.5 L43,61 M65,59.5 L57,61" stroke="#6dffb0" stroke-width="5" stroke-linecap="round" filter="url(#blur2)" opacity="0.8"/>
<g transform="translate(50 74)"><path d="M-14,-3 Q0,2 14,-3 L12,9 Q0,14 -12,9 Z" fill="url(#bone)" ${ink}/><path d="M-7,-1 L-6.6,11 M0,0 L0,12 M7,-1 L6.6,11" stroke="${INK}" stroke-width="1.8"/></g>`);

save("vigil_hood", `${halo(50, 24, 24, "#ffc04a", 0.85)}
<path d="M50,16 Q24,20 21,50 Q20,72 13,87 Q32,93 50,92 Q68,93 87,87 Q80,72 79,50 Q76,20 50,16 Z" fill="url(#robe)" ${ink}/>
<path d="M50,16 Q76,20 79,50 Q80,72 87,87 Q68,93 50,92 Z" fill="#120a22" opacity="0.35"/>
<path d="M50,31 Q33,35 32,54 Q32,69 50,82 Q68,69 68,54 Q67,35 50,31 Z" fill="#0a0608" stroke="#f0c463" stroke-width="3"/>
<path d="M50,40 Q40,44 40,56 Q40,68 50,76 Q60,68 60,56 Q60,44 50,40 Z" fill="#ffb13d" opacity="0.35" filter="url(#blur)"/>
<path d="M40,54 L47,57.5 L41,59.6 Z M60,54 L53,57.5 L59,59.6 Z" fill="#ffe9a8"/><path d="M40,54 L47,57.5 L41,59.6 Z M60,54 L53,57.5 L59,59.6 Z" fill="#ffd772" filter="url(#blur2)"/>
<path d="M36,29 Q50,20 64,29 L62,35 Q50,27 38,35 Z" fill="url(#gold)" ${ink}/>
<path d="M50,1 Q61,14 57,23 Q54,29 50,29 Q46,29 43,23 Q39,14 50,1 Z" fill="url(#flame)" ${ink}/><path d="M50,12 Q54,18 52.4,23 Q51.6,26 50,26 Q48.4,26 47.6,23 Q46,18 50,12 Z" fill="#fffbe0"/>
<g fill="none" stroke="#f0c463" stroke-width="2" opacity="0.9"><path d="M27,50 Q25,70 21,87"/><path d="M73,50 Q75,70 79,87"/></g>
<path d="M50,82 L55,88 L50,95 L45,88 Z" fill="url(#gold)" ${ink}/>
${sparks([[22, 26, 4], [79, 24, 4]], "#ffe3a0")}`);

save("shrine_plate", `${halo(50, 46, 28, "#ffb52e", 0.55)}
<path d="M8,34 Q4,14 28,12 L38,30 L31,46 Q12,48 8,34 Z M92,34 Q96,14 72,12 L62,30 L69,46 Q88,48 92,34 Z" fill="url(#gold)" ${ink}/>
<path d="M14,34 Q14,20 28,19 L33,30 L29,40 Q17,41 14,34 Z M86,34 Q86,20 72,19 L67,30 L71,40 Q83,41 86,34 Z" fill="url(#steel)" ${ink}/>
<path d="M31,13 Q40,23 50,23 Q60,23 69,13 L75,34 Q71,48 75,59 Q66,68 50,70 Q34,68 25,59 Q29,48 25,34 Z" fill="url(#silver)" ${ink}/>
<path d="M50,23 Q60,23 69,13 L75,34 Q71,48 75,59 Q66,68 50,70 Z" fill="#1d242b" opacity="0.3"/>
<path d="M31,13 Q40,23 50,23 Q60,23 69,13" fill="none" stroke="#e8b44a" stroke-width="3.4"/>
<path d="M28,64 Q40,71 50,71 Q60,71 72,64 L74,76 Q62,83 50,83 Q38,83 26,76 Z" fill="url(#gold)" ${ink}/>
<path d="M27,77 Q40,84 50,84 Q60,84 73,77 L75,87 Q62,95 50,95 Q38,95 25,87 Z" fill="url(#silver)" ${ink}/>
<circle cx="50" cy="47" r="15" fill="#3a2410" ${ink}/><circle cx="50" cy="47" r="15" fill="none" stroke="#f0c463" stroke-width="2.6"/>
<path d="M50,32 Q60,44 57,52 Q54.4,58.6 50,58.6 Q45.6,58.6 43,52 Q40,44 50,32 Z" fill="url(#flame)" stroke="${INK}" stroke-width="1.5"/><path d="M50,43 Q54,49 52.4,53.4 Q51.6,56 50,56 Q48.4,56 47.6,53.4 Q46,49 50,43 Z" fill="#fffbe0"/>
${shine("M31,24 Q28,32 30,41", 1.8)}`);

const wing = `<path d="M0,0 Q-6,-18 -26,-25 Q-25,-16 -19,-12 Q-27,-12 -29,-5 Q-24,0 -18,0 Q-25,2 -24,9 Q-14,14 0,9 Z" fill="url(#silver)" ${ink}/><g fill="none" stroke="#56707c" stroke-width="1.7" stroke-linecap="round"><path d="M-19,-12 Q-10,-8 -5,-1"/><path d="M-18,0 Q-11,1 -6,4"/></g>`;
save("wind_leather", `${halo(50, 50, 28, "#5fe0a0", 0.4)}
<path d="M36,15 L24,25 L15,44 L25,52 L30,42 L28,88 Q50,95 72,88 L70,42 L75,52 L85,44 L76,25 L64,15 Q58,25 50,25 Q42,25 36,15 Z" fill="url(#moss)" ${ink}/>
<path d="M50,25 Q58,25 64,15 L76,25 L85,44 L75,52 L70,42 L72,88 Q61,92 50,92 Z" fill="#081208" opacity="0.35"/>
<path d="M36,15 Q42,25 50,25 Q58,25 64,15 L71,20 Q63,37 50,39 Q37,37 29,20 Z" fill="url(#hide)" ${ink}/>
<g transform="translate(29 30)">${wing}</g><g transform="translate(71 30) scale(-1 1)">${wing}</g>
<path d="M50,39 L50,92" stroke="#101c0c" stroke-width="2"/>
<g stroke="#d8f0b8" stroke-width="1.8" stroke-linecap="round"><path d="M45,46 L55,51 M55,46 L45,51"/><path d="M45,55 L55,60 M55,55 L45,60"/><path d="M45,64 L55,69 M55,64 L45,69"/></g>
<path d="M28.4,75 Q50,83 71.6,75 L72,82 Q50,90 28,82 Z" fill="#33200f" ${ink}/><path d="M50,74 L57,81 L50,88 L43,81 Z" fill="url(#emerald)" ${ink}/>
<g fill="none" stroke="#c9f7dc" stroke-width="2.6" stroke-linecap="round" opacity="0.85"><path d="M5,64 Q14,58 20,64 Q23,70 17,71"/><path d="M95,66 Q86,60 80,66 Q77,72 83,73"/><path d="M6,78 L19,78"/><path d="M81,82 L94,82"/></g>`);

save("riposte", `${halo(50, 52, 26, "#ffcf5a", 0.5)}
<g transform="rotate(-38 52 56)"><path d="M52,-2 L55.6,6 L55.6,60 L48.4,60 L48.4,6 Z" fill="url(#steelV)" ${ink}/><path d="M52,2 L52,58" stroke="#fff" stroke-width="1" opacity="0.6"/></g>
<g transform="rotate(38 52 56)"><path d="M52,-2 L55.6,6 L55.6,60 L48.4,60 L48.4,6 Z" fill="url(#steelV)" ${ink}/><path d="M52,2 L52,58" stroke="#fff" stroke-width="1" opacity="0.6"/></g>
<path d="${hand}" fill="url(#steel)" ${ink}/>
<g fill="none" stroke="${INK}" stroke-width="1.7" stroke-linecap="round" opacity="0.85"><path d="M32,30 L41,30 M43.4,22 L53.8,22 M43.2,32 L53.8,32 M56,25 L66.6,26 M55.4,35 L65.8,36 M71,36 L77,38 M19,42 L27,38"/></g>
<path d="M36,45 L65,47 L67,63 L35,63 Z" fill="url(#gold)" ${ink}/>
<path d="M51,46.6 L57.6,54.6 L51,62.6 L44.4,54.6 Z" fill="url(#ruby)" stroke="${INK}" stroke-width="1.6"/>
<path d="M29,72 L72,72 L76,95 L27,95 Z" fill="url(#steelV)" ${ink}/><path d="M29,75.6 L72.8,75.6 M27.6,90.4 L75.4,90.4" stroke="#e8b44a" stroke-width="3.2"/>
${shine("M34.4,20 L35,28", 1.6, 0.8)}${shine("M46.4,12 L46.4,20", 1.6, 0.8)}`);

save("star_wraps", `${halo(50, 54, 28, "#5fb7ff", 0.7)}
<path d="${hand}" fill="url(#robe)" ${ink}/>
<path d="M43,42 L43,48 M54,42 L54,48 M65,45 L64,50" stroke="${INK}" stroke-width="1.8" stroke-linecap="round"/>
<g fill="none" stroke="#dfe8f8" stroke-width="2.2" opacity="0.9"><path d="M31.6,30 L41.2,33 M43,23 L54,26 M55.8,28 L66,31 M69.4,38 L76,41"/></g>
<path d="M59.6,46.6 A13.6,13.6 0 1 0 63.4,66 A10.6,10.6 0 1 1 59.6,46.6 Z" fill="url(#silver)" ${ink}/>
${star(57, 57, 8.6)}<circle cx="57" cy="56.6" r="1.8" fill="#fff"/>
<path d="M31,75 L70,75 L74,95 L28,95 Z" fill="#1d2d5c" ${ink}/><path d="M31,78 L70.4,78 M28.6,91.4 L73.4,91.4" stroke="#dfe8f8" stroke-width="2.8"/>
<g fill="#dff2ff"><circle cx="38" cy="84.6" r="1.6"/><circle cx="51" cy="84.6" r="2.2"/><circle cx="64" cy="84.6" r="1.6"/></g>
<path d="M97,4 Q88,14 84,20" stroke="#bfe4ff" stroke-width="2.6" stroke-linecap="round" opacity="0.8"/>${star(80, 25, 7, "#eaf7ff")}
${sparks([[17, 20, 5], [88, 60, 4], [12, 62, 3]], "#dff2ff")}`);

const flameWing = `<path d="M0,6 Q-8,-4 -14,-26 Q-22,-20 -21,-10 Q-30,-14 -34,-26 Q-41,-8 -30,6 Q-38,6 -42,0 Q-40,18 -22,22 Q-8,24 0,18 Z" fill="url(#flame)" ${ink}/><path d="M-2,12 Q-14,8 -18,-8 M-6,16 Q-20,16 -28,6" fill="none" stroke="#a22a06" stroke-width="1.8" stroke-linecap="round"/>`;
save("phoenix_heart", `${halo(50, 58, 32, "#ff5a1e", 0.75)}
${chain("#e6b04a", "M22,6 Q26,26 45,33 M78,6 Q74,26 55,33")}
<g transform="translate(44 54)">${flameWing}</g><g transform="translate(56 54) scale(-1 1)">${flameWing}</g>
<path d="M50,92 Q22,72 26,53 Q30,40 42,42 Q48,43 50,49 Q52,43 58,42 Q70,40 74,53 Q78,72 50,92 Z" fill="url(#gold)" ${ink}/>
<path d="M50,83 Q31,68 33,56 Q36,48 42.6,49.4 Q48,51 50,58 Q52,51 57.4,49.4 Q64,48 67,56 Q69,68 50,83 Z" fill="url(#ruby)" ${ink}/>
<path d="M50,58 L56,68 L50,83 L44,68 Z" fill="#ffd27a" opacity="0.55"/>
<path d="M38,57 Q39,53 43,53.6" fill="none" stroke="#fff" stroke-width="2.6" stroke-linecap="round" opacity="0.9"/>
<circle cx="50" cy="36" r="5" fill="url(#gold)" ${ink}/>
${sparks([[50, 16, 4.4], [14, 84, 3.6], [86, 84, 3.6]], "#ffd27a")}`);

save("ring_paths", `${halo(34, 30, 18, "#ff4430", 0.6)}${halo(66, 30, 18, "#a45cff", 0.7)}
<g fill="none"><ellipse cx="37" cy="66" rx="23" ry="22" stroke="${INK}" stroke-width="12"/><ellipse cx="37" cy="66" rx="23" ry="22" stroke="url(#gold)" stroke-width="8"/>
<ellipse cx="63" cy="66" rx="23" ry="22" stroke="${INK}" stroke-width="12"/><ellipse cx="63" cy="66" rx="23" ry="22" stroke="url(#silver)" stroke-width="8"/>
<path d="M43,87.2 A23,22 0 0 0 59,72" stroke="${INK}" stroke-width="12"/><path d="M41.4,87.6 A23,22 0 0 0 59.4,71" stroke="url(#gold)" stroke-width="8"/></g>
<path d="M50,8 L50,48 Q36,46 31,34 Q30,20 50,8 Z" fill="url(#ruby)" ${ink}/><path d="M50,8 L50,48 Q64,46 69,34 Q70,20 50,8 Z" fill="url(#amethyst)" ${ink}/>
<path d="M50,8 L50,48" stroke="#fff3d0" stroke-width="2.4"/>
<path d="M30,34 Q34,48 50,50 Q66,48 70,34 L74,42 Q68,56 50,57 Q32,56 26,42 Z" fill="url(#gold)" ${ink}/>
<path d="M37,27 Q40,20 45,17" fill="none" stroke="#fff" stroke-width="2.4" stroke-linecap="round" opacity="0.85"/>
${sparks([[18, 20, 4.4]], "#ffb3a6")}${sparks([[82, 20, 4.4]], "#e2ccff")}`);

save("ring_miser", `${halo(50, 28, 24, "#ffbf3a", 0.6)}
<ellipse cx="50" cy="67" rx="31" ry="26" fill="url(#iron)" ${ink}/><ellipse cx="50" cy="69" rx="19" ry="15.6" fill="#120f0c" ${ink}/>
<g fill="url(#gold)" stroke="${INK}" stroke-width="1.2"><circle cx="25" cy="62" r="2.8"/><circle cx="75" cy="62" r="2.8"/><circle cx="27" cy="78" r="2.8"/><circle cx="73" cy="78" r="2.8"/><circle cx="39" cy="88.4" r="2.8"/><circle cx="61" cy="88.4" r="2.8"/></g>
<path d="M27,36 L32,54 L68,54 L73,36 Z" fill="url(#iron)" ${ink}/><path d="M29,42 L71,42" stroke="#e8b44a" stroke-width="2.6"/>
<circle cx="50" cy="28" r="22" fill="url(#gold)" ${ink}/><circle cx="50" cy="28" r="16.4" fill="#c98f2e" stroke="#7a5015" stroke-width="2"/>
<path d="M50,15 L60,22 L60,30 Q58,38 50,42 Q42,38 40,30 L40,22 Z" fill="url(#emerald)" ${ink}/><path d="M50,15 L60,22 L60,30 Q58,38 50,42 Z" fill="#04200f" opacity="0.4"/>
<path d="M43.6,24 L48,20.6" stroke="#fff" stroke-width="2.4" stroke-linecap="round" opacity="0.85"/>
<g><ellipse cx="84" cy="90" rx="11" ry="4.6" fill="url(#gold)" ${ink}/><ellipse cx="82" cy="85" rx="11" ry="4.6" fill="url(#gold)" ${ink}/><ellipse cx="15" cy="91" rx="10" ry="4.2" fill="url(#gold)" ${ink}/></g>
${shine("M31,24 Q34,13 43,9", 2.2, 0.8)}`);

save("thunderstep", `${halo(48, 58, 30, "#5f8dff", 0.75)}
<g ${ink}><path d="M52,58 Q58,28 92,8 Q91,22 83,29 Q91,29 88,38 Q82,45 76,45 Q80,49 74,55 Q66,60 52,64 Z" fill="url(#silver)"/></g>
<g fill="none" stroke="#5a6478" stroke-width="2" stroke-linecap="round"><path d="M83,29 Q69,35 61,47"/><path d="M76,45 Q68,47 61,54"/></g>
<ellipse cx="40" cy="65" rx="30" ry="20" fill="url(#gold)" ${ink}/><ellipse cx="40" cy="61.4" rx="22.6" ry="12.6" fill="#0d1226" ${ink}/>
<path d="M18.4,65 A22.6,13 0 0 0 61.6,65 A25.6,17 0 0 1 18.4,65 Z" fill="#fff" opacity="0.3"/>
<circle cx="40" cy="80" r="5.6" fill="url(#sapphire)" ${ink}/><circle cx="23" cy="75" r="3" fill="url(#sapphire)" stroke="${INK}" stroke-width="1.2"/><circle cx="57" cy="75" r="3" fill="url(#sapphire)" stroke="${INK}" stroke-width="1.2"/>
${bolt(34, 36, 1.2, 10)}${bolt(80, 77, 0.85, -12)}${bolt(12, 80, 0.55, 14)}`);

// --- Forged, tier 4: unique ---------------------------------------------------------------------------------------------------

save("worldsplitter", `${halo(50, 84, 30, "#ff5a12", 0.9)}${halo(50, 28, 24, "#5f8dff", 0.75)}
<path d="M4,82 L20,76 L34,80 L43,77 L46,96 L4,96 Z M96,82 L80,76 L66,80 L57,77 L54,96 L96,96 Z" fill="#3a322c" ${ink}/>
<path d="M43,77 L46,96 L54,96 L57,77 Z" fill="url(#flame)"/><path d="M34,80 L26,90 M66,80 L74,90 M20,76 L14,86 M80,76 L86,86" stroke="#ff8a2a" stroke-width="2.4" stroke-linecap="round"/>
<path d="M50,92 L39,74 L41,58 L36,50 L40,34 L60,34 L64,50 L59,58 L61,74 Z" fill="url(#steelV)" ${ink}/>
<path d="M50,92 L61,74 L59,58 L64,50 L60,34 L50,34 Z" fill="#142c58" opacity="0.5"/>
<path d="M50,38 L46,50 L54,56 L46,68 L52,74 L50,86" fill="none" stroke="#6fb0ff" stroke-width="7" stroke-linejoin="round" filter="url(#blur2)"/><path d="M50,38 L46,50 L54,56 L46,68 L52,74 L50,86" fill="none" stroke="#f6fbff" stroke-width="2.8" stroke-linejoin="round" stroke-linecap="round"/>
<path d="M18,22 Q26,30 40,28 L60,28 Q74,30 82,22 Q84,38 66,38 L34,38 Q16,38 18,22 Z" fill="url(#gold)" ${ink}/>
<path d="M50,24 L58,33 L50,42 L42,33 Z" fill="url(#ruby)" ${ink}/>
<rect x="45.6" y="9" width="8.8" height="17" fill="#22355c" ${ink}/><path d="M46,14 L54,11.6 M46,20 L54,17.6" stroke="#9fc0ee" stroke-width="1.5"/>
<path d="M50,1 L55,6 L50,12 L45,6 Z" fill="url(#gold)" ${ink}/>
${bolt(19, 56, 0.95, 12)}${bolt(82, 56, 0.95, -12)}
${sparks([[30, 68, 3.4], [71, 70, 3.4]], "#ffd27a")}`);

// The glass has no end: its sand runs round a figure of eight.
const eight = "M50,33 C34,23 34,1 50,1 C66,1 66,23 50,33 C34,43 34,65 50,65 C66,65 66,43 50,33 Z";
save("endless_hour", `${halo(50, 34, 32, "#ffb52e", 0.7)}
<path d="M46.6,62 L53.4,62 L52.6,101 L47.4,101 Z" fill="url(#wood)" ${ink}/><g stroke="#e9b850" stroke-width="3"><path d="M46.6,80 L53.4,80"/><path d="M46.8,85 L53.2,85"/></g>
<circle cx="50" cy="33" r="30" fill="none" stroke="${INK}" stroke-width="10.4"/><circle cx="50" cy="33" r="30" fill="none" stroke="url(#robe)" stroke-width="7"/><circle cx="50" cy="33" r="30" fill="none" stroke="#a6ecff" stroke-width="3" stroke-dasharray="2 6.4 5 4.4"/>
<path d="M50,31 C37,22 38,5 50,5 C62,5 63,22 50,31 Z M50,35 C37,44 38,61 50,61 C62,61 63,44 50,35 Z" fill="#c8ecff" fill-opacity="0.55"/>
<path d="M41,17 L59,17 Q57,26 50,31 Q43,26 41,17 Z" fill="#ffc64a"/><path d="M41.4,55 Q44,48 50,46 Q56,48 58.6,55 Q55,61 50,61 Q45,61 41.4,55 Z" fill="#ffb52e"/><path d="M50,29 L50,49" stroke="#fff0b8" stroke-width="2.4"/>
<path d="${eight}" fill="none" stroke="${INK}" stroke-width="9.6"/><path d="${eight}" fill="none" stroke="url(#gold)" stroke-width="5.8"/>
<path d="M50,25 L57,33 L50,41 L43,33 Z" fill="url(#sapphire)" ${ink}/><path d="M50,25 L52,33 L50,41 L47,33 Z" fill="#fff" opacity="0.45"/>
<path d="M36,65 L64,65 L58,74 L42,74 Z" fill="url(#gold)" ${ink}/><circle cx="50" cy="69.6" r="2.6" fill="url(#sapphire)" stroke="${INK}" stroke-width="1.1"/>
${sparks([[84, 24, 5], [84, 74, 4], [15, 78, 4]], "#ffe9b0")}`);

const antler = `<path d="M0,0 Q-10,-8 -12,-22 Q-18,-20 -24,-26 Q-14,-26 -12,-32 Q-12,-42 -20,-50 Q-6,-46 -4,-32 Q2,-34 4,-44 Q8,-30 2,-22 Q-2,-14 8,-4 Z" fill="url(#bone)" ${ink}/>`;
save("bone_king", `${halo(50, 44, 34, "#3fe08a", 0.55)}
<g transform="translate(30 50)">${antler}</g><g transform="translate(70 50) scale(-1 1)">${antler}</g>
${spike(50, 34, 0, 32)}${spike(41, 35, -2, 23)}${spike(59, 35, 2, 23)}
<path d="M23,52 Q24,32 50,31 Q76,32 77,52 Q77,62 70,67 L68,78 L32,78 L30,67 Q23,62 23,52 Z" fill="url(#bone)" ${ink}/>
<path d="M50,31 Q76,32 77,52 Q77,62 70,67 L68,78 L50,78 Z" fill="#5a4a2a" opacity="0.3"/>
<path d="M29,52 Q38,46 46,53 Q46,63 37,64 Q29,63 29,52 Z M71,52 Q62,46 54,53 Q54,63 63,64 Q71,63 71,52 Z" fill="#07100b" stroke="${INK}" stroke-width="1.4"/>
<g fill="#7dffbc"><circle cx="38.6" cy="56.6" r="3.4"/><circle cx="61.4" cy="56.6" r="3.4"/></g><g fill="#5dffa8" filter="url(#blur2)" opacity="0.9"><circle cx="38.6" cy="56.6" r="5.6"/><circle cx="61.4" cy="56.6" r="5.6"/></g>
<path d="M50,61 L54,70 L46,70 Z" fill="#07100b"/>
<path d="M32,75 Q50,82 68,75 L66,90 Q50,97 34,90 Z" fill="url(#bone)" ${ink}/><path d="M40,78 L40.6,92 M46.6,79.4 L47,93.6 M53.4,79.4 L53,93.6 M60,78 L59.4,92" stroke="${INK}" stroke-width="1.8"/>
<path d="M22,40 Q50,28 78,40 L77,49 Q50,38 23,49 Z" fill="url(#gold)" ${ink}/><g fill="url(#emerald)" stroke="${INK}" stroke-width="1.3"><path d="M50,32 L55.4,38.4 L50,45 L44.6,38.4 Z"/><circle cx="33" cy="41.4" r="3"/><circle cx="67" cy="41.4" r="3"/></g>`);

save("sanctuary_plate", `<g stroke="#ffe08a" stroke-width="3" stroke-linecap="round" opacity="0.85">${Array.from({ length: 11 }, (_, i) => { const a = Math.PI + i * Math.PI / 10, c = Math.cos(a), s = Math.sin(a); return `<path d="M${(50 + c * 37).toFixed(1)},${(44 + s * 33).toFixed(1)} L${(50 + c * 45).toFixed(1)},${(44 + s * 40).toFixed(1)}"/>`; }).join("")}</g>
${halo(50, 42, 34, "#ffc24a", 0.75)}
<path d="M7,40 Q0,18 26,14 L38,30 L31,50 Q12,54 7,40 Z M93,40 Q100,18 74,14 L62,30 L69,50 Q88,54 93,40 Z" fill="url(#gold)" ${ink}/>
<path d="M12,30 Q18,20 28,20 M88,30 Q82,20 72,20 M12,40 Q20,44 30,42 M88,40 Q80,44 70,42" fill="none" stroke="#fff0b8" stroke-width="2.2" stroke-linecap="round"/>
<path d="M30,14 Q40,24 50,24 Q60,24 70,14 L77,36 Q72,50 76,62 Q66,72 50,74 Q34,72 24,62 Q28,50 23,36 Z" fill="url(#silver)" ${ink}/>
<path d="M50,24 Q60,24 70,14 L77,36 Q72,50 76,62 Q66,72 50,74 Z" fill="#1d242b" opacity="0.25"/>
<path d="M30,14 Q40,24 50,24 Q60,24 70,14" fill="none" stroke="#e8b44a" stroke-width="4"/>
<path d="M27,68 Q40,76 50,76 Q60,76 73,68 L76,88 Q62,97 50,97 Q38,97 24,88 Z" fill="url(#gold)" ${ink}/><path d="M26,78 Q40,86 50,86 Q60,86 74,78" fill="none" stroke="${INK}" stroke-width="2"/>
<path d="M35,66 L35,44 Q35,30 50,27 Q65,30 65,44 L65,66 Z" fill="#2c1a08" ${ink}/><path d="M35,66 L35,44 Q35,30 50,27 Q65,30 65,44 L65,66" fill="none" stroke="#f0c463" stroke-width="3"/>
<path d="M50,33 L57,48 L54,64 L46,64 L43,48 Z" fill="#fff3c4" ${ink}/><path d="M50,33 L52,48 L50,64 L46,64 L43,48 Z" fill="#ffc64a"/><path d="M50,33 L57,48 L54,64 L46,64 L43,48 Z" fill="#fff3c4" filter="url(#blur)" opacity="0.7"/>
<path d="M39,66 L61,66 L64,72 L36,72 Z" fill="url(#gold)" ${ink}/>`);

save("sunheart", `${halo(50, 54, 40, "#ff9a1e", 0.9)}
${chain("#ffd27a", "M20,2 Q24,16 40,23 M80,2 Q76,16 60,23")}
<g ${ink}>${Array.from({ length: 12 }, (_, i) => `<path d="M43,${i % 2 ? 27 : 32} Q${i % 2 ? 52 : 50},${i % 2 ? 18 : 20} 50,${i % 2 ? 9 : 17} Q${i % 2 ? 60 : 56},${i % 2 ? 18 : 22} 57,${i % 2 ? 27 : 32} Z" transform="rotate(${i * 30} 50 56)" fill="url(#${i % 2 ? "flame" : "gold"})"/>`).join("")}</g>
<circle cx="50" cy="56" r="27" fill="url(#gold)" ${ink}/><circle cx="50" cy="56" r="21.6" fill="#7a1408" ${ink}/>
<path d="M50,74 Q32,61 34,50 Q37,42 43.6,43.6 Q48.4,45 50,50.6 Q51.6,45 56.4,43.6 Q63,42 66,50 Q68,61 50,74 Z" fill="url(#flame)" ${ink}/>
<path d="M50,68 Q39,59 40.6,52.6 Q42.6,48.6 46,50 Q49,51.6 50,56 Q51,51.6 54,50 Q57.4,48.6 59.4,52.6 Q61,59 50,68 Z" fill="#fffbe0"/><circle cx="50" cy="57" r="12" fill="#fff3b0" filter="url(#blur)" opacity="0.8"/>
${shine("M26,60 Q25,44 37,35", 2.2, 0.85)}`);

const comet = (x, y, s) => `<g transform="translate(${x} ${y}) scale(${s})"><path d="M-3.6,-4 Q8,-24 30,-36 Q16,-16 5,3 Z" fill="#6fb8ff" opacity="0.75" filter="url(#blur2)"/><path d="M-4,-3.4 Q8,-20 26,-32 Q14,-14 4,3.4 Z" fill="url(#flame)" stroke="${INK}" stroke-width="${1.4 / s}" stroke-linejoin="round"/>${star(-1, 1, 9.6, "#eaf7ff")}</g>`;
save("cometfall", `${halo(50, 56, 32, "#ff7a2a", 0.55)}${halo(50, 52, 20, "#5fb7ff", 0.8)}
<path d="${hand}" fill="#1d2d5c" ${ink}/><path d="M57,18 Q59,11 64,13 Q68,14 67,21 L65,45 L70,30 Q73,24 77,27 Q80,29 78,35 L71,60 L68,88 L52,88 L54,42 Z" fill="#0a1230" opacity="0.45"/>
<g fill="none" stroke="#f0c463" stroke-width="2.4" opacity="0.95"><path d="M31.6,30 L41.2,33 M43,23 L54,26 M55.8,28 L66,31 M69.4,38 L76,41"/></g>
<circle cx="51" cy="57" r="13" fill="url(#gold)" ${ink}/><circle cx="51" cy="57" r="9.4" fill="url(#ruby)" stroke="${INK}" stroke-width="1.5"/>${star(51, 57, 7.4, "#fff3c4")}
<path d="M29,75 L72,75 L77,96 L26,96 Z" fill="url(#gold)" ${ink}/><path d="M30,82 L74,82 L75.4,90 L28,90 Z" fill="#1d2d5c" stroke="${INK}" stroke-width="1.3"/><g fill="#fff3c4"><circle cx="39" cy="86" r="1.7"/><circle cx="51" cy="86" r="2.3"/><circle cx="63" cy="86" r="1.7"/></g>
${comet(17, 52, 0.9)}${comet(84, 70, 0.62)}${comet(72, 36, 0.72)}`);

// --- Artefacts ------------------------------------------------------------------------------------------------------------------

// The blade is the bolt.
const lightning = "M52,-8 L60,14 L53.5,17 L61,36 L54,39 L58,63 L43,63 L46.5,46 L39.5,43 L46,25 L40,22 Z";
save("skybreaker", `${halo(62, 34, 30, "#5fa8ff", 0.95)}
<g transform="rotate(45 50 50)">
<path d="${lightning}" fill="none" stroke="#7fc0ff" stroke-width="9" stroke-linejoin="round" filter="url(#blur2)" opacity="0.9"/>
<path d="${lightning}" fill="#f4faff" ${ink}/><path d="M52,-8 L60,14 L53.5,17 L61,36 L54,39 L58,63 L51,63 L50,41 L54,37 L48,20 L51,16 Z" fill="#5b9df5" opacity="0.8"/>
<path d="M18,50 Q24,62 38,61 L62,61 Q76,62 82,50 Q86,68 67,72 L33,72 Q14,68 18,50 Z" fill="url(#gold)" ${ink}/><path d="M24,59 Q32,66 41,66 M76,59 Q68,66 59,66" fill="none" stroke="#fff0b8" stroke-width="1.8" stroke-linecap="round"/>
<path d="M50,57 L58,66.5 L50,76 L42,66.5 Z" fill="url(#sapphire)" ${ink}/><path d="M50,57 L53,66.5 L50,76 L46,66.5 Z" fill="#fff" opacity="0.45"/>
<rect x="45.8" y="75" width="8.4" height="16" fill="#5a1a2a" ${ink}/><g stroke="#f3abb6" stroke-width="1.5"><path d="M46.2,80.4 L53.8,77.8"/><path d="M46.2,86.4 L53.8,83.8"/></g>
<circle cx="50" cy="95" r="5.6" fill="url(#gold)" ${ink}/>
</g>
<g fill="none" stroke-linejoin="round" stroke-linecap="round"><path d="M18,18 L26,27 L21,33 L31,44 M69,84 L77,77 L80,84 L89,72" stroke="#7fc0ff" stroke-width="6" filter="url(#blur2)"/><path d="M18,18 L26,27 L21,33 L31,44 M69,84 L77,77 L80,84 L89,72" stroke="${INK}" stroke-width="5.4"/><path d="M18,18 L26,27 L21,33 L31,44 M69,84 L77,77 L80,84 L89,72" stroke="#f4faff" stroke-width="3"/></g>
${star(17, 17, 6.4, "#f4faff")}${star(89, 71, 6.4, "#f4faff")}`);

// A crown on a band, and how far its word carries.
save("ring_command", `${halo(50, 40, 32, "#ffb52e", 0.75)}
<g fill="none" stroke="#ffd884" stroke-linecap="round"><path d="M18,54 A36,36 0 0 1 82,54" stroke-width="3" opacity="0.95"/><path d="M8,50 A46,46 0 0 1 92,50" stroke-width="2.4" opacity="0.6"/></g>
${band("url(#gold)")}
<path d="M24,60 L30,66 M76,60 L70,66 M33,80 L38,75 M67,80 L62,75" stroke="#7a5015" stroke-width="2.2" stroke-linecap="round"/>
<path d="M29,48 L23,20 L37,32 L50,12 L63,32 L77,20 L71,48 Q50,55 29,48 Z" fill="url(#gold)" ${ink}/><path d="M50,12 L63,32 L77,20 L71,48 Q60,51.6 50,51.6 Z" fill="#6d4512" opacity="0.3"/>
<path d="M30,43 Q50,49 70,43 L71,48 Q50,55 29,48 Z" fill="#fff0b8" ${ink}/>
<path d="M50,25 L57.5,34 L50,43 L42.5,34 Z" fill="url(#ruby)" ${ink}/><path d="M50,25 L52.6,34 L50,43 L46.4,34 Z" fill="#fff" opacity="0.4"/>
<g stroke="${INK}" stroke-width="1.6"><circle cx="23" cy="19" r="4.2" fill="url(#ruby)"/><circle cx="77" cy="19" r="4.2" fill="url(#ruby)"/><circle cx="50" cy="10.5" r="4.6" fill="url(#ruby)"/></g>`);

// What strikes it goes back.
save("answering_shield", `${halo(42, 50, 34, "#9fd4ff", 0.7)}
<path d="M42,8 Q58,17 76,16 Q79,58 42,93 Q5,58 8,16 Q26,17 42,8 Z" fill="url(#gold)" ${ink}/>
<path d="M42,16.4 Q55,23.4 69,23 Q70,55 42,83 Q14,55 15,23 Q29,23.4 42,16.4 Z" fill="url(#silver)" ${ink}/>
<path d="M42,16.4 Q55,23.4 69,23 Q70,55 42,83 Z" fill="#27406a" opacity="0.4"/><path d="M19,28 L31,27 L22,49 Q18,38 19,28 Z M37,25 L42,23 L27,58 L24.6,54 Z" fill="#fff" opacity="0.85"/>
<g fill="none" stroke-linejoin="round" stroke-linecap="round"><path d="M96,14 L62,41" stroke="${INK}" stroke-width="8.4"/><path d="M96,14 L62,41" stroke="#e0302f" stroke-width="4.8"/></g>
<path d="M55,49 L88,79 L92,73 L97,95 L75,93 L81,87 L50,58 Z" fill="#7fc0ff" filter="url(#blur2)"/><path d="M55,49 L88,79 L92,73 L97,95 L75,93 L81,87 L50,58 Z" fill="#f4faff" ${ink}/>
${star(54, 47, 15, "#fff3c4")}${star(54, 47, 7, "#ffffff")}`);

save("horn_echoes", `${halo(64, 26, 30, "#3fe0c4", 0.8)}
<g fill="none" stroke-linecap="round"><path d="M49,17 A21,21 0 0 1 89,20" stroke="#8ffff0" stroke-width="4.6"/><path d="M40,12 A31,31 0 0 1 98,15" stroke="#5fe8d2" stroke-width="3.6" opacity="0.8"/><path d="M31,8 A41,41 0 0 1 60,-8" stroke="#5fe8d2" stroke-width="3" opacity="0.5"/></g>
<path d="M54,25 Q56,56 41,60 Q26,62 21,43 L12,46 Q12,84 44,84 Q82,82 87,31 Q70,38 54,25 Z" fill="url(#bone)" ${ink}/>
<path d="M87,31 Q82,82 44,84 Q20,84 14,60 Q24,76 46,73 Q72,68 75,34 Z" fill="#5a4a2a" opacity="0.4"/>
<path d="M53,41 Q66,50 84,46 L82,55 Q65,59 51,49 Z M31,58 Q28,70 32,82 L42,84 Q37,72 41,60 Z" fill="url(#gold)" ${ink}/><g fill="url(#emerald)" stroke="${INK}" stroke-width="1.4"><circle cx="67" cy="51" r="4"/><circle cx="36" cy="71" r="3.8"/></g>
<path d="M10,48 L8,38 L20,33 L23,43 Z" fill="url(#gold)" ${ink}/>
<ellipse cx="70.5" cy="27.5" rx="18.5" ry="7.6" transform="rotate(10 70.5 27.5)" fill="url(#gold)" ${ink}/><ellipse cx="70.5" cy="27" rx="13" ry="4.4" transform="rotate(10 70.5 27)" fill="#0c3a36" stroke="${INK}" stroke-width="1.4"/><ellipse cx="70.5" cy="26" rx="9" ry="2.6" transform="rotate(10 70.5 26)" fill="#8ffff0"/>`);

// Broken once, and whole again: light holds the pieces.
save("undying_mask", `${halo(50, 46, 38, "#fff0b0", 0.8)}
<g stroke="#ffe8a0" stroke-width="3.4" stroke-linecap="round">${Array.from({ length: 13 }, (_, i) => { const a = Math.PI * (0.94 + i * 1.12 / 12), c = Math.cos(a), s = Math.sin(a), far = i % 2 ? 41 : 47; return `<path d="M${(50 + c * 35).toFixed(1)},${(47 + s * 37).toFixed(1)} L${(50 + c * far).toFixed(1)},${(47 + s * far).toFixed(1)}"/>`; }).join("")}</g>
<path d="M50,13 Q76,13 79,40 Q80,60 68,79 Q60,92 50,92 Q40,92 32,79 Q20,60 21,40 Q24,13 50,13 Z" fill="url(#gold)" ${ink}/>
<path d="M50,13 Q76,13 79,40 Q80,60 68,79 Q60,92 50,92 Z" fill="#5a3208" opacity="0.32"/>
<path d="M27,40 Q36,31 46,41 M73,40 Q64,31 54,41" fill="none" stroke="#6d4512" stroke-width="3.4" stroke-linecap="round"/>
<path d="M28,50 Q37,41 46,51 Q37,57 28,50 Z M72,50 Q63,41 54,51 Q63,57 72,50 Z" fill="#fff" stroke="${INK}" stroke-width="2"/><path d="M28,50 Q37,41 46,51 Q37,57 28,50 Z M72,50 Q63,41 54,51 Q63,57 72,50 Z" fill="#bfe9ff" filter="url(#blur2)" opacity="0.8"/>
<path d="M50,46 L55.4,64 Q50,68 44.6,64 Z" fill="#ffe6a0" stroke="${INK}" stroke-width="1.6" stroke-linejoin="round"/>
<path d="M38,75 Q44,71 50,73 Q56,71 62,75 Q56,82 50,82 Q44,82 38,75 Z" fill="#8a3a1a" ${ink}/><path d="M39,75 Q50,78 61,75" fill="none" stroke="${INK}" stroke-width="1.6"/>
<path d="M50,17 L56,25 L50,33 L44,25 Z" fill="url(#amethyst)" ${ink}/>
<g fill="none" stroke-linejoin="round" stroke-linecap="round"><path d="M73,24 L65,33 L69,40 L61,58 L66,65 L58,88 M66,65 L76,66 M65,33 L58,30" stroke="#fff6cf" stroke-width="6" filter="url(#blur2)"/><path d="M73,24 L65,33 L69,40 L61,58 L66,65 L58,88 M66,65 L76,66 M65,33 L58,30" stroke="#fffdf0" stroke-width="2.6"/></g>
${shine("M27,46 Q27,26 41,19", 2.2, 0.85)}`);

save("wellspring_orb", `${halo(50, 42, 38, "#39c8ff", 0.9)}
<path d="M30,80 Q50,72 70,80 L76,94 Q50,101 24,94 Z" fill="url(#gold)" ${ink}/><path d="M27,88 Q50,81 73,88" fill="none" stroke="${INK}" stroke-width="1.8"/>
<circle cx="50" cy="44" r="29" fill="url(#sapphire)" ${ink}/>
<g fill="none" stroke-linecap="round"><path d="M50,44 Q50,34 60,35 Q71,38 68,51 Q63,64 47,62 Q30,58 32,40 Q36,24 53,22" stroke="#aef0ff" stroke-width="7" filter="url(#blur2)"/><path d="M50,44 Q50,34 60,35 Q71,38 68,51 Q63,64 47,62 Q30,58 32,40 Q36,24 53,22" stroke="#e8fbff" stroke-width="3.6"/></g>
<circle cx="50" cy="45" r="6" fill="#fff"/><circle cx="50" cy="45" r="9" fill="#fff" filter="url(#blur2)" opacity="0.8"/>
<path d="M26,84 Q10,66 17,44 L24,48 Q22,62 36,76 Z M74,84 Q90,66 83,44 L76,48 Q78,62 64,76 Z" fill="url(#gold)" ${ink}/><path d="M50,86 L45,72 L50,64 L55,72 Z" fill="url(#gold)" ${ink}/>
${shine("M30,32 Q35,22 45,19", 2.8, 0.9)}
${bolt(16, 22, 0.62, -24)}${bolt(86, 24, 0.62, 24)}${sparks([[33, 6, 4.6], [68, 7, 4.6], [50, 4, 6]], "#e8fbff")}`);

// The forge's tab: a hammer over an anvil.
save("forge", `${halo(50, 56, 22, "#ff9a3c", 0.75)}
<path d="M14,54 L78,54 Q92,54 95,46 L95,64 Q80,68 66,68 L63,78 L74,88 L74,94 L28,94 L28,88 L39,78 L36,68 Q18,68 14,54 Z" fill="url(#iron)" ${ink}/>
<path d="M14,54 L78,54 Q92,54 95,46 L95,51 Q90,59 78,59 L17,59 Z" fill="url(#steel)" stroke="${INK}" stroke-width="1.4"/>
<g transform="rotate(-32 46 32)"><rect x="42.6" y="20" width="7" height="46" transform="rotate(90 46 32)" fill="url(#wood)" ${ink}/><path d="M34,14 L56,14 L56,46 L34,46 Z" fill="url(#steelV)" ${ink}/><path d="M34,20 L56,20 M34,40 L56,40" stroke="#4fc3cf" stroke-width="3"/></g>
${sparks([[24, 42, 5], [66, 45, 5], [14, 30, 3.6], [80, 32, 3.6]], "#ffe08a")}`);

// A plain coin for prices.
save("gold", `<ellipse cx="53" cy="56" rx="40" ry="40" fill="#6d4512"/><circle cx="50" cy="50" r="41" fill="url(#gold)" stroke="${INK}" stroke-width="4"/><circle cx="50" cy="50" r="29" fill="#c98f2e" stroke="#7a5015" stroke-width="4"/>
<path d="M50,31 L58,50 L50,69 L42,50 Z" fill="#ffeeb0" stroke="#7a5015" stroke-width="2.4"/>${shine("M17,45 Q20,24 38,16", 5, 0.8)}`);

// Behind the hero on the character sheet: a lit niche with a floor to stand on. Stretched to the space there is.
writeFileSync(join(OUT, "alcove.svg"), `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 180">
<defs>
<radialGradient id="lit" cx="0.5" cy="0.62" r="0.62"><stop offset="0" stop-color="#6b5334"/><stop offset="0.5" stop-color="#35291d"/><stop offset="1" stop-color="#100d0c"/></radialGradient>
<linearGradient id="stone" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4b443b"/><stop offset="1" stop-color="#262220"/></linearGradient>
<linearGradient id="floor" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#57452e"/><stop offset="1" stop-color="#1b1511"/></linearGradient>
</defs>
<rect width="100" height="180" fill="url(#stone)"/>
<g stroke="#15120f" stroke-width="1" opacity="0.8">${[18, 36, 54, 72, 90, 108, 126, 144, 162].map((y, i) => `<path d="M0,${y} H100"/><path d="M${i % 2 ? 5 : 9},${y} V${y - 18} M${i % 2 ? 95 : 91},${y} V${y - 18}"/>`).join("")}</g>
<path d="M12,180 V52 Q12,8 50,8 Q88,8 88,52 V180 Z" fill="#0c0a09"/>
<path d="M14.5,180 V52 Q14.5,10.5 50,10.5 Q85.5,10.5 85.5,52 V180 Z" fill="url(#lit)" stroke="#8a6528" stroke-width="1.3"/>
<path d="M14.5,152 H85.5 V180 H14.5 Z" fill="url(#floor)"/>
<path d="M14.5,152 H85.5" stroke="#8a6528" stroke-width="0.8" opacity="0.7"/>
<ellipse cx="50" cy="168" rx="30" ry="7" fill="#000" opacity="0.4"/>
</svg>\n`);

// --- Empty places -------------------------------------------------------------------------------------------------------------

const shape = (name, d) => save("slot_" + name, `<g fill="#fff" stroke="#fff" stroke-width="2" stroke-linejoin="round" fill-rule="evenodd">${d}</g>`);
shape("weapon", `<g transform="rotate(45 50 50)"><path d="M50,8 L55,16 L55,62 L45,62 L45,16 Z"/><rect x="33" y="64" width="34" height="6" rx="2"/><rect x="47" y="71" width="6" height="14"/><circle cx="50" cy="89" r="4"/></g>`);
shape("helmet", `<path d="M26,46 Q26,18 50,16 Q74,18 74,46 L72,72 Q62,82 50,86 Q38,82 28,72 Z M31,47 L31,54 L46,57 L46,51 Z M69,47 L69,54 L54,57 L54,51 Z"/>`);
shape("armour", `<path d="M32,15 Q40,24 50,24 Q60,24 68,15 L86,26 L84,42 L73,42 L74,86 Q50,94 26,86 L27,42 L16,42 L14,26 Z"/>`);
shape("gloves", `<path d="${hand}"/>`);
shape("necklace", `<path d="M14,12 Q16,42 44,50 M86,12 Q84,42 56,50" fill="none" stroke-width="5"/><path d="M50,46 L66,62 L50,88 L34,62 Z"/>`);
shape("ring", `<path d="M50,38 A27,26 0 1 0 50.1,38 Z M50,46 A19,18 0 1 1 49.9,46 Z"/><path d="M50,10 L62,22 L56,36 L44,36 L38,22 Z"/>`);
shape("trinket", `<path d="M50,10 L60,40 L90,50 L60,60 L50,90 L40,60 L10,50 L40,40 Z M50,42 L58,50 L50,58 L42,50 Z"/>`);
shape("artefact", `<path d="M28,12 L72,12 L71,20 L86,20 Q88,46 66,51 Q61,60 54,63 L54,74 L66,78 L66,88 L34,88 L34,78 L46,74 L46,63 Q39,60 34,51 Q12,46 14,20 L29,20 Z M21,26 Q21,40 31,44 L29.6,26 Z M79,26 Q79,40 69,44 L70.4,26 Z"/>`);
