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

// --- Backs and frames, one per tier; trinkets have theirs --------------------------------------------------------------

const TIERS = {
  1: { back: "#4a3524", metal: ["#d9a878", "#96653a", "#4c2f18"], pips: 1 },
  2: { back: "#30465c", metal: ["#f2f7ff", "#9fb3c9", "#4d5c70"], pips: 2 },
  3: { back: "#6a4a12", metal: ["#fff0b8", "#e6ae3c", "#7c5210"], pips: 3 },
  trinket: { back: "#432a66", metal: ["#ecd8ff", "#a47ad8", "#4a2d74"], pips: 0 },
  empty: { back: "#15130f", metal: ["#5d564b", "#3f3a32", "#201d19"], pips: 0 },
};
for (const [name, t] of Object.entries(TIERS)) {
  save("back_" + name, `<defs><radialGradient id="b" cx="0.5" cy="0.44" r="0.68"><stop offset="0" stop-color="${t.back}"/><stop offset="1" stop-color="#0b0806"/></radialGradient></defs>
<rect x="3" y="3" width="94" height="94" rx="7" fill="url(#b)"/>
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
${[0, 90, 180, 270].map(corner).join("")}${pips}`);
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
