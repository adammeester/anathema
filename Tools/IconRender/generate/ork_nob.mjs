import { write, glow, embers, bolt, glowPath, rays, star, stunStars, chevrons, f } from "./lib.mjs";

const A = "#6fd12e"; // Ork Varkesh (DevouringRoar green, with red and brass)
const RED = "#d8261c";
const BRASS = "#d9a441";
const SKIN = "#4f8a22";

// The Big Choppa: a crude cleaver of riveted scrap on a wrapped haft. Blade along +x from the grip at the origin.
const choppa = (t) => `<g transform="${t}">
<rect x="-30" y="-3.5" width="30" height="7" rx="2" fill="#3a2614" stroke="#0c0806"/>
<g stroke="#1a1008" stroke-width="1"><line x1="-26" y1="-3.5" x2="-23" y2="3.5"/><line x1="-20" y1="-3.5" x2="-17" y2="3.5"/><line x1="-14" y1="-3.5" x2="-11" y2="3.5"/></g>
<path d="M-2,-9 L30,-14 Q44,-12 46,2 L40,10 L-2,8 Z" fill="url(#metal)" stroke="#0c0c0a" stroke-width="1.6"/>
<path d="M30,-13 Q43,-11 45,2" fill="none" stroke="#eef4ff" stroke-width="1" opacity="0.7"/>
<path d="M8,-6 L22,-8 L24,4 L8,5 Z" fill="#8a3a1a" opacity="0.55"/>
<g fill="${BRASS}"><circle cx="2" cy="-4" r="1.6"/><circle cx="2" cy="4" r="1.6"/><circle cx="14" cy="-6" r="1.4"/><circle cx="26" cy="-8" r="1.4"/></g>
<polyline points="10,8 14,11 18,8 22,11 26,8" fill="none" stroke="#2a2a26" stroke-width="1"/>
</g>`;

// A stikkbomb: wooden handle, tin head, a lit fuse.
const stikk = (t) => `<g transform="${t}">
<rect x="-2.2" y="0" width="4.4" height="22" rx="1" fill="#7a5428" stroke="#2a1a0a" stroke-width="0.9"/>
<rect x="-6" y="-12" width="12" height="13" rx="2" fill="#5a6a44" stroke="#141a0c" stroke-width="1.2"/>
<g stroke="#2a3218" stroke-width="0.8"><line x1="-6" y1="-8" x2="6" y2="-8"/><line x1="-6" y1="-3" x2="6" y2="-3"/></g>
<path d="M0,-12 Q4,-18 2,-22" fill="none" stroke="#c8b890" stroke-width="1"/>
${star(2, -23, 3.6, 1.2, 6, "#ffcf5a")}
</g>`;

// A big green Ork fist / klaw: three iron talons.
const klaw = (t) => `<g transform="${t}">
<rect x="-12" y="-4" width="20" height="18" rx="3" fill="#3a3630" stroke="#0c0c0a" stroke-width="1.5"/>
<g fill="${BRASS}"><circle cx="-7" cy="0" r="1.5"/><circle cx="3" cy="0" r="1.5"/><circle cx="-7" cy="9" r="1.5"/><circle cx="3" cy="9" r="1.5"/></g>
<path d="M-10,-4 Q-16,-18 -8,-30 Q-6,-20 -4,-4 Z" fill="url(#metal)" stroke="#0c0c0a" stroke-width="1.2"/>
<path d="M-2,-4 Q-2,-22 8,-32 Q6,-20 4,-4 Z" fill="url(#metal)" stroke="#0c0c0a" stroke-width="1.2"/>
<path d="M8,4 Q22,0 24,-14 Q16,-6 8,-4 Z" fill="url(#metal)" stroke="#0c0c0a" stroke-width="1.2"/>
<rect x="-10" y="14" width="16" height="16" fill="#2a2622" stroke="#0c0c0a" stroke-width="1.2"/>
</g>`;

// An Ork head, shouting: green, tusks, red eyes, open jaw.
const shout = (t) => `<g transform="${t}">
<path d="M-20,-8 Q-22,-30 0,-32 Q22,-30 20,-8 L18,4 L-18,4 Z" fill="${SKIN}" stroke="#14200a" stroke-width="2"/>
<path d="M-16,-14 L-4,-10 M16,-14 L4,-10" stroke="#14200a" stroke-width="3" stroke-linecap="round"/>
<ellipse cx="-9" cy="-6" rx="4" ry="2.6" fill="${RED}"/><ellipse cx="9" cy="-6" rx="4" ry="2.6" fill="${RED}"/>
<path d="M-18,2 Q0,6 18,2 L14,24 Q0,30 -14,24 Z" fill="#1a0806" stroke="#14200a" stroke-width="2"/>
<path d="M-18,2 Q-24,10 -16,26 Q-10,26 -14,24 Z" fill="${SKIN}" stroke="#14200a" stroke-width="1.5"/>
<path d="M18,2 Q24,10 16,26 Q10,26 14,24 Z" fill="${SKIN}" stroke="#14200a" stroke-width="1.5"/>
<path d="M-12,6 L-10,-4 L-7,6 Z M12,6 L10,-4 L7,6 Z" fill="#e8dcb8" stroke="#3a3020" stroke-width="0.8"/>
<g fill="#e8dcb8"><path d="M-8,4 l2,4 l2,-4 Z"/><path d="M4,4 l2,4 l2,-4 Z"/><path d="M-6,24 l2,-4 l2,4 Z"/><path d="M2,24 l2,-4 l2,4 Z"/></g>
</g>`;

const dust = (x, y, s = 1) => `<g transform="translate(${x} ${y}) scale(${s})" fill="#8a7a6a" opacity="0.5"><circle cx="-8" cy="0" r="6"/><circle cx="2" cy="-3" r="7"/><circle cx="10" cy="1" r="5"/></g>`;
const blast = (cx, cy, r) => `${star(cx, cy, r, r * 0.45, 10, "#ff8a2a", 'opacity="0.9"')}${star(cx, cy, r * 0.6, r * 0.28, 10, "#ffd27a")}<circle cx="${cx}" cy="${cy}" r="${f(r * 0.22)}" fill="#ffffff"/>`;

write("Varkesh", A, {
  // Big Choppa: a cleave across the front.
  FangRake: `${glow(0, -4, 44)}
${glowPath("M-44,20 A46,46 0 0 1 34,-32", A, "#eaffd0", 3)}
${choppa("translate(-4 14) rotate(-40) scale(0.95)")}
${embers([[36, -6], [-36, -18], [-14, -40]], "#c8ff8a")}`,

  // Kustom Volley: a spray of slugs from a crude barrel.
  CinderVolley: `${glow(10, -4, 44)}
<path d="M-40,14 L-4,4 L-2,14 L-34,26 Z" fill="#3a3630" stroke="#0c0c0a" stroke-width="1.6"/>
<rect x="-6" y="-2" width="20" height="10" rx="1.5" transform="rotate(-15 4 3)" fill="url(#metal)" stroke="#0c0c0a" stroke-width="1.4"/>
<path d="M-30,22 L-26,34 L-18,32 L-22,20 Z" fill="#5a3a1a" stroke="#0c0806"/>
<g fill="${BRASS}"><circle cx="-24" cy="15" r="1.6"/><circle cx="-12" cy="11" r="1.6"/></g>
${star(18, -2, 10, 4, 8, "#ffcf5a", 'opacity="0.9"')}
${bolt("22,-4 48,-20", "#ffb040", "#fff4cc", 1.6)}${bolt("24,-2 50,-4", "#ffb040", "#fff4cc", 1.6)}${bolt("22,0 46,12", "#ffb040", "#fff4cc", 1.6)}${bolt("26,-6 42,-30", "#ffb040", "#fff4cc", 1.4)}`,

  // InfernalBreath (talent gun): a crude nozzle under a fuel drum, throwing a tongue of flame.
  CinderVolley_InfernalBreath: `${glow(12, -4, 44)}
<path d="M10,2 Q30,-34 50,-24 Q42,-14 54,-4 Q40,-2 48,18 Q28,10 10,6 Z" fill="#e8501a" opacity="0.95"/>
<path d="M12,2 Q28,-20 42,-14 Q36,-6 42,0 Q34,2 36,10 Q24,8 12,5 Z" fill="#ffb040"/>
<path d="M13,3 Q22,-6 30,-4 Q28,2 28,5 Q20,6 13,5 Z" fill="#fff4cc"/>
<path d="M-42,12 L-6,0 L14,-2 L14,9 L-4,14 L-36,26 Z" fill="#3a3630" stroke="#0c0c0a" stroke-width="1.6"/>
<rect x="6" y="-5" width="9" height="17" rx="2" fill="url(#metal)" stroke="#0c0c0a" stroke-width="1.4"/>
<rect x="-32" y="-18" width="22" height="26" rx="6" transform="rotate(-18 -21 -5)" fill="${RED}" stroke="#1a0604" stroke-width="1.8"/>
<path d="M-30,-6 L-10,-13" stroke="#1a0604" stroke-width="2"/>
<g fill="${BRASS}"><circle cx="-26" cy="16" r="1.6"/><circle cx="-14" cy="12" r="1.6"/></g>
${embers([[44, -32], [52, 10], [30, -36], [34, 24]], "#ffb040")}`,

  // FurnaceGlob Launcha (talent gun): a red-nosed rocket on its way out, trailing fire.
  CinderVolley_FurnaceGlob: `${glow(6, -4, 44)}
<g transform="rotate(-28)">
<path d="M-22,-8 Q-44,-14 -56,0 Q-44,14 -22,8 Z" fill="#e8501a" opacity="0.9"/>
<path d="M-22,-5 Q-36,-8 -44,0 Q-36,8 -22,5 Z" fill="#ffd27a"/>
<path d="M-22,-9 L-34,-22 L-14,-10 Z M-22,9 L-34,22 L-14,10 Z" fill="${RED}" stroke="#1a0604" stroke-width="1.6"/>
<rect x="-24" y="-10" width="46" height="20" rx="3" fill="url(#metal)" stroke="#0c0c0a" stroke-width="1.8"/>
<path d="M22,-12 Q44,-8 50,0 Q44,8 22,12 Z" fill="${RED}" stroke="#1a0604" stroke-width="1.8"/>
<path d="M26,-5 Q36,-4 41,-1" fill="none" stroke="#ff9a7a" stroke-width="1.8" stroke-linecap="round"/>
<path d="M4,-10 L4,10 M-12,-10 L-12,10" stroke="#0c0c0a" stroke-width="1.6"/>
<g fill="${BRASS}"><circle cx="-4" cy="-6" r="1.5"/><circle cx="-4" cy="6" r="1.5"/><circle cx="14" cy="-6" r="1.5"/><circle cx="14" cy="6" r="1.5"/></g>
</g>
${embers([[-46, 34], [-30, 40], [-52, 16]], "#ffb040")}`,

  // 'Ere We Go!: barrelling forward in a sprint, bowling someone over.
  HuntingRush: `${glow(8, 0, 44)}
<g stroke="#d8c8a8" stroke-width="2.5" stroke-linecap="round" opacity="0.5"><line x1="-52" y1="-14" x2="-24" y2="-14"/><line x1="-56" y1="2" x2="-22" y2="2"/><line x1="-52" y1="18" x2="-24" y2="18"/></g>
${dust(-30, 34, 1.4)}
<path d="M-14,-24 Q8,-34 22,-18 Q30,0 18,20 Q-4,30 -16,14 Q-24,-4 -14,-24 Z" fill="${SKIN}" stroke="#14200a" stroke-width="2"/>
<path d="M-6,-20 Q12,-24 18,-10" fill="none" stroke="#9ae05a" stroke-width="1.6" opacity="0.6"/>
<rect x="-12" y="-6" width="30" height="12" rx="3" fill="#3a3630" stroke="#0c0c0a" stroke-width="1.4"/>
<g fill="${RED}"><path d="M-4,-24 L6,-30 L10,-20 Z"/></g>
${chevrons(32, 0, 2, 7, 8, A, 0.9)}
${stunStars(40, -26, 7)}`,

  // Tendril Grab: the klaw snapping shut on someone, then the throw.
  TendrilSnare: `${glow(0, -4, 44)}
${klaw("translate(-4 6) rotate(-10) scale(1.15)")}
<g fill="none" stroke="${A}" stroke-width="2.4" stroke-linecap="round" opacity="0.85"><path d="M22,-26 Q40,-20 44,0"/><polyline points="38,-6 44,0 48,-8"/></g>
<g stroke="#ffffff" stroke-width="1.6" stroke-linecap="round" opacity="0.6"><line x1="-30" y1="-30" x2="-24" y2="-24"/><line x1="-36" y1="-14" x2="-28" y2="-14"/></g>`,

  // Tendril Krush: the klaw squeezing shut, sparks and red.
  TendrilSnare_EX: `${glow(0, -4, 44)}
<circle r="40" fill="${RED}" opacity="0.18" filter="url(#blur4)"/>
${klaw("translate(-2 6) scale(1.2)")}
${star(2, -26, 12, 4, 8, "#ffcf7a", 'opacity="0.9"')}${star(2, -26, 6, 2, 8, "#ffffff")}
<g stroke="${RED}" stroke-width="3" stroke-linecap="round"><line x1="-34" y1="-26" x2="-22" y2="-22"/><line x1="36" y1="-26" x2="24" y2="-22"/><line x1="-38" y1="-4" x2="-26" y2="-6"/><line x1="40" y1="-4" x2="28" y2="-6"/></g>`,

  // MagmaSeed: a lobbed stick grenade, fuse lit, on its arc.
  MagmaSeed: `${glow(4, 6, 44)}
<path d="M-40,34 Q-10,-40 30,22" fill="none" stroke="#e8d8a8" stroke-width="2" stroke-dasharray="4 4" opacity="0.6"/>
${stikk("translate(-2 -8) rotate(35) scale(1.25)")}
${blast(30, 26, 14)}`,

  // MagmaSeed Bundle: three bombs in a line.
  MagmaSeed_EX: `${glow(0, 6, 44)}
${stikk("translate(-24 -8) rotate(-20) scale(0.95)")}${stikk("translate(0 -16) rotate(0) scale(1.05)")}${stikk("translate(24 -8) rotate(20) scale(0.95)")}
${blast(-26, 32, 9)}${blast(0, 34, 10)}${blast(26, 32, 9)}`,

  // 'It Me!: a grinning Ork head behind a guard arc, a blow bursting off it.
  BaredFangs: `${glow(0, 0, 46)}
${shout("translate(-8 8) scale(0.85)")}
${glowPath("M14,-40 Q46,-8 26,38", A, "#eaffd0", 3)}
<path d="M54,-34 L34,-18 L40,-14 L30,-8" fill="none" stroke="${RED}" stroke-width="4" stroke-linecap="round" stroke-linejoin="round" opacity="0.9"/>
${star(33, -12, 13, 5, 8, "#ffcf5a", 'opacity="0.95"')}${star(33, -12, 6, 2.4, 8, "#ffffff")}
${embers([[-40, -26], [-44, 10], [44, 14], [10, -46]], "#c8ff8a")}`,

  // WAAAGH!: the head roaring in a green blaze.
  DevouringRoar: `${glow(0, 0, 50)}
<circle r="44" fill="${A}" opacity="0.22" filter="url(#blur4)"/>
${rays(0, 0, 30, 52, 16, A, 3, 0.7)}
${star(0, 0, 48, 34, 16, A, 'opacity="0.35"')}
${shout("translate(0 2) scale(1.05)")}
${embers([[-38, -30], [36, -34], [-40, 26], [40, 28], [0, -46]], "#c8ff8a")}`,
});
