// The five upgradeable buildings, three levels each, modelled at rotation R0 (entrance on the -x side,
// which faces the viewer's front-left). Every level reads as a step up:
//   Lv1 natural  - straw roof, plain wood, 3 seats
//   Lv2 upgraded - terracotta/orange roof, lights, plants, a flag, 5 seats
//   Lv3 flagship - teal roof with gold trim, tall silhouette, flags, torches/lamps, 7 seats

import { box, cbox, prism, cone, bush, hipRoof, gableRoof, frustum, lounger, solid, shade } from './engine.mjs';

export const C = {
  deck: '#C8874F', deckEdge: '#8A5530', post: '#6E4524', darkWood: '#7A4A28', wall: '#EDEAE3', wallWood: '#B98A5A',
  straw: '#EDBF5E', strawDark: '#C9963F', orange: '#E39A3E', terracotta: '#E0703F', teal: '#2FA3A0', tealDark: '#227F7D',
  gold: '#F0BE3C', window: '#2F86C6', door: '#5B3A22', red: '#E0533F', white: '#F4F2EC', cushion: '#4FA7D9',
  plant: '#3FA548', plantDark: '#2E8A3B', pot: '#9A4E2B', water: '#4FD3E6', waterLight: '#92E8F2', rim: '#F4F1EA',
  stone: '#E8DFCF', stoneEdge: '#BFAF94', sand: '#D9CBB0', sandEdge: '#A89676', flagRed: '#E5483A', flagYellow: '#F7C843',
  light: '#FFE27A', cream: '#EFE3C2', rock: '#9AA0A6', board: '#2E3A3F', glass: '#7CC7E8',
};

const FLAT = { flat: true, shadow: false };

// ---- props ---------------------------------------------------------------------------------------

function stool(x, y, z0, color = C.red) {
  return [prism(x, y, 0.022, z0, z0 + 0.24, C.post, 6), prism(x, y, 0.075, z0 + 0.24, z0 + 0.3, color, 8)];
}

function flag(x, y, z0, h, color, opts = {}) {
  const top = z0 + h, len = opts.len ?? 0.3;
  return [
    prism(x, y, 0.018, z0, top, opts.pole ?? '#E9E6DF', 6),
    box(x - 0.006, y + 0.025, top - 0.2, x + 0.006, y + 0.025 + len, top - 0.03, color),
    prism(x, y, 0.03, top, top + 0.04, C.gold, 6),
  ];
}

function plant(x, y, z0, r = 0.1, h = 0.32) {
  return [prism(x, y, r * 0.75, z0, z0 + 0.12, C.pot, 8), bush(x, y, z0 + 0.12, r * 1.15, h, C.plant)];
}

function palm(x, y, z0, h = 1.1) {
  const out = [prism(x, y, 0.04, z0, z0 + h, '#9A6B3F', 6)];
  out.push(bush(x, y, z0 + h - 0.12, 0.3, 0.34, C.plantDark));
  return out;
}

/** A row of little bulbs from p0 to p1 (world points). */
function lights(p0, p1, n, color = C.light) {
  const out = [];
  for (let i = 0; i < n; i++) {
    const t = n === 1 ? 0.5 : i / (n - 1);
    const p = [0, 1, 2].map((k) => p0[k] + (p1[k] - p0[k]) * t);
    out.push(cbox(p[0], p[1], 0.022, 0.022, p[2] - 0.045, p[2], color, FLAT));
  }
  return out;
}

function torch(x, y, z0, h = 0.7) {
  return [
    prism(x, y, 0.025, z0, z0 + h, '#7A4A28', 6),
    prism(x, y, 0.045, z0 + h, z0 + h + 0.06, '#5B3A22', 6),
    cone(x, y, 0.04, z0 + h + 0.06, z0 + h + 0.2, ['#FF9A2E', '#FFD24A'], 4, FLAT),
  ];
}

function lamp(x, y, z0, h = 0.75) {
  return [
    prism(x, y, 0.022, z0, z0 + h, '#3B4650', 6),
    cbox(x, y, 0.05, 0.05, z0 + h, z0 + h + 0.1, C.light, { flat: true }),
    cone(x, y, 0.07, z0 + h + 0.1, z0 + h + 0.16, '#3B4650', 4, { phase: Math.PI / 4 }),
  ];
}

function umbrella(x, y, z0, colors, h = 0.7, r = 0.3) {
  return [prism(x, y, 0.015, z0, z0 + h - 0.06, '#E9E6DF', 6), cone(x, y, r, z0 + h - 0.06, z0 + h + 0.08, colors, 8)];
}

/** A café table with a chair on each side along y. */
function table(x, y, z0, top = C.deck, chair = C.darkWood, cloth = null) {
  const out = [
    prism(x, y, 0.025, z0, z0 + 0.26, C.post, 6),
    prism(x, y, 0.13, z0 + 0.26, z0 + 0.3, cloth ?? top, 8),
  ];
  for (const s of [-1, 1]) {
    const cy = y + s * 0.22;
    out.push(cbox(x, cy, 0.075, 0.06, z0, z0 + 0.17, chair));
    out.push(cbox(x, cy + s * 0.05, 0.075, 0.012, z0 + 0.17, z0 + 0.36, chair));
  }
  return out;
}

/** Thin boxes on the four outer faces of a wall block: windows (and a door on -x). */
function windows(x0, y0, x1, y1, z0, z1, nx, ny, color = C.window) {
  const out = [], t = 0.014, h = (z1 - z0);
  const zA = z0 + h * 0.28, zB = z0 + h * 0.78;
  const spread = (a, b, n) => [...Array(n).keys()].map((i) => a + ((b - a) * (i + 0.5)) / n);
  for (const yc of spread(y0, y1, ny)) {
    const w = Math.min(0.11, ((y1 - y0) / ny) * 0.3);
    out.push(box(x0 - t, yc - w, zA, x0, yc + w, zB, color), box(x1, yc - w, zA, x1 + t, yc + w, zB, color));
  }
  for (const xc of spread(x0, x1, nx)) {
    const w = Math.min(0.11, ((x1 - x0) / nx) * 0.3);
    out.push(box(xc - w, y0 - t, zA, xc + w, y0, zB, color), box(xc - w, y1, zA, xc + w, y1 + t, zB, color));
  }
  return out;
}

/** A sloped striped awning on the -x face of a wall at x = xw. */
function awning(xw, y0, y1, zTop, depth, drop, stripes, colors) {
  const out = [], th = 0.03;
  for (let i = 0; i < stripes; i++) {
    const a = y0 + ((y1 - y0) * i) / stripes, b = y0 + ((y1 - y0) * (i + 1)) / stripes;
    const q = [[xw, a, zTop], [xw, b, zTop], [xw - depth, b, zTop - drop], [xw - depth, a, zTop - drop]];
    const v = [...q, ...q.map(([x, y, z]) => [x, y, z - th])];
    const col = colors[i % colors.length];
    out.push(solid(v, [
      { idx: [0, 1, 2, 3], color: col }, { idx: [4, 7, 6, 5], color: shade(col, 0.7) },
      { idx: [0, 4, 5, 1], color: col }, { idx: [1, 5, 6, 2], color: col },
      { idx: [2, 6, 7, 3], color: col }, { idx: [3, 7, 4, 0], color: col },
    ]));
  }
  return out;
}

const deckSlab = (n, z = 0.1, top = C.deck, side = C.deckEdge, inset = 0.06) =>
  box(inset, inset, 0, n - inset, n - inset, z, { top, side });

// ---- Beach Bar (2x2) ------------------------------------------------------------------------------

function beachBar(level) {
  const base = [deckSlab(2)];
  const s = [];
  const z0 = 0.1;
  const eave = [0, 1.1, 1.22, 1.32][level];
  // corner posts
  for (const [x, y] of [[0.16, 0.16], [1.84, 0.16], [0.16, 1.84], [1.84, 1.84]]) s.push(cbox(x, y, 0.05, 0.05, z0, eave, C.post));

  // back shelf with bottles
  s.push(box(1.58, 0.45, z0, 1.76, 1.55, 0.78, { top: C.cream, side: C.darkWood }));
  const bottleCols = ['#3FA548', '#E39A3E', '#4FA7D9', '#E0533F', '#F4F2EC'];
  const nb = 2 + level * 2;
  for (let i = 0; i < nb; i++) s.push(prism(1.67, 0.55 + (i * 0.9) / (nb - 1), 0.022, 0.78, 0.9, bottleCols[i % 5], 6));

  // counter (front-left; L-shaped from Lv2) + stools on the guest side
  const counterTop = (x0, y0, x1, y1) => [
    box(x0, y0, z0, x1, y1, 0.5, { top: C.cream, side: level === 3 ? C.tealDark : '#A0683A' }),
    box(x0 - 0.04, y0 - 0.04, 0.5, x1 + 0.03, y1 + 0.03, 0.56, level === 3 ? C.gold : C.cream),
  ];
  if (level === 1) {
    s.push(...counterTop(0.55, 0.45, 0.8, 1.55));
    for (const y of [0.65, 1.0, 1.35]) s.push(...stool(0.3, y, z0));
  } else {
    const far = level === 2 ? 1.55 : 1.7;
    s.push(...counterTop(0.52, 0.48, 0.76, far));
    s.push(...counterTop(0.8, 0.48, far, 0.72));
    if (level === 2) {
      for (const y of [0.8, 1.1, 1.4]) s.push(...stool(0.28, y, z0));
      for (const x of [1.1, 1.4]) s.push(...stool(x, 0.26, z0));
    } else {
      for (const y of [0.68, 0.95, 1.22, 1.49]) s.push(...stool(0.28, y, z0));
      for (const x of [0.98, 1.25, 1.52]) s.push(...stool(x, 0.26, z0));
    }
  }
  // drinks on the counter
  s.push(prism(0.66, 1.05, 0.03, 0.56, 0.64, '#3FA548', 6), prism(0.64, 0.7, 0.028, 0.56, 0.62, '#E39A3E', 6));

  if (level === 1) {
    // chalkboard and a straw pyramid roof
    s.push(box(0.1, 1.42, z0, 0.14, 1.68, 0.5, C.board));
    s.push(box(-0.12, -0.12, eave, 2.12, 2.12, eave + 0.06, C.strawDark));
    s.push(hipRoof(-0.12, -0.12, 2.12, 2.12, eave + 0.06, 1.85, C.straw));
  } else if (level === 2) {
    s.push(...plant(1.78, 0.45, z0, 0.1, 0.35));
    s.push(...plant(0.3, 1.75, z0, 0.09, 0.3));
    s.push(box(-0.15, -0.15, eave, 2.15, 2.15, eave + 0.07, '#B8692A'));
    s.push(frustum(-0.15, -0.15, 2.15, 2.15, eave + 0.07, 1.5, 0.72, C.orange));
    s.push(box(0.6, 0.6, 1.5, 1.4, 1.4, 1.72, C.darkWood));
    s.push(box(0.36, 0.36, 1.72, 1.64, 1.64, 1.77, '#B8692A'));
    s.push(hipRoof(0.36, 0.36, 1.64, 1.64, 1.77, 2.3, C.orange));
    s.push(...flag(1, 1, 2.3, 0.5, C.flagRed));
    s.push(...lights([-0.1, 0.0, eave - 0.07], [-0.1, 2.0, eave - 0.07], 8));
    s.push(...lights([0.0, -0.1, eave - 0.07], [2.0, -0.1, eave - 0.07], 8));
  } else {
    s.push(...torch(0.1, 0.42, z0), ...torch(0.42, 0.1, z0));
    s.push(...plant(1.8, 0.5, z0, 0.1, 0.38));
    // neon sign over the back shelf
    s.push(box(1.62, 0.6, 0.92, 1.66, 1.4, 1.12, { top: '#FF5FA2', side: '#FF5FA2', x: '#FF5FA2' }, { flat: true, shadow: false }));
    // three-tier teal pagoda roof with gold trim
    s.push(box(-0.18, -0.18, eave, 2.18, 2.18, eave + 0.07, C.gold));
    s.push(frustum(-0.18, -0.18, 2.18, 2.18, eave + 0.07, 1.62, 0.52, C.teal));
    s.push(box(0.4, 0.4, 1.62, 1.6, 1.6, 1.75, C.darkWood));
    s.push(box(0.15, 0.15, 1.75, 1.85, 1.85, 1.8, C.gold));
    s.push(frustum(0.15, 0.15, 1.85, 1.85, 1.8, 2.03, 0.42, C.teal));
    s.push(box(0.62, 0.62, 2.03, 1.38, 1.38, 2.1, C.gold));
    s.push(hipRoof(0.5, 0.5, 1.5, 1.5, 2.1, 2.62, C.teal));
    s.push(...flag(1, 1, 2.62, 0.55, C.flagRed, { len: 0.36 }));
    s.push(...lights([-0.12, 0.0, eave - 0.07], [-0.12, 2.0, eave - 0.07], 9));
    s.push(...lights([0.0, -0.12, eave - 0.07], [2.0, -0.12, eave - 0.07], 9));
  }
  return { size: 2, base, solids: s };
}

// ---- Restaurant (3x3) -----------------------------------------------------------------------------

function restaurant(level) {
  const base = [box(0.05, 0.05, 0, 2.95, 2.95, 0.08, { top: C.stone, side: C.stoneEdge })];
  const s = [];
  const z0 = 0.08;
  if (level === 1) {
    // rustic kitchen hut at the back
    s.push(box(2.0, 1.55, z0, 2.85, 2.85, 0.85, C.wallWood));
    s.push(box(1.986, 2.05, z0, 2.0, 2.35, 0.62, C.door));
    s.push(box(2.25, 1.536, 0.4, 2.6, 1.55, 0.66, C.window));
    s.push(box(1.9, 1.45, 0.85, 2.95, 2.95, 0.9, C.strawDark));
    s.push(gableRoof(1.9, 1.45, 2.95, 2.95, 0.9, 1.45, 'x', C.straw, C.wallWood));
    // serving counter
    s.push(box(1.55, 1.7, z0, 1.75, 2.6, 0.45, { top: C.cream, side: '#A0683A' }));
    for (const [x, y] of [[0.65, 0.75], [0.65, 1.95], [1.55, 0.7]]) s.push(...table(x, y, z0));
    s.push(box(0.12, 1.2, z0, 0.16, 1.45, 0.5, C.board));
    s.push(...plant(2.7, 0.3, z0, 0.1, 0.3));
  } else if (level === 2) {
    s.push(box(1.85, 1.0, z0, 2.9, 2.9, 1.0, C.wall));
    s.push(box(1.836, 1.75, z0, 1.85, 2.15, 0.7, C.door));
    s.push(...windows(1.85, 1.0, 2.9, 2.9, z0, 1.0, 2, 3));
    s.push(box(1.83, 1.6, 0.74, 1.845, 2.3, 0.94, { top: C.red, side: C.red }));
    s.push(box(1.75, 0.9, 1.0, 3.0, 3.0, 1.06, '#B8552E'));
    s.push(hipRoof(1.75, 0.9, 3.0, 3.0, 1.06, 1.62, C.terracotta));
    // pergola with string lights over the terrace
    for (const [x, y] of [[0.25, 0.25], [0.25, 2.75], [1.6, 0.25], [1.6, 2.75]]) s.push(cbox(x, y, 0.04, 0.04, z0, 1.0, C.post));
    s.push(box(0.2, 0.2, 1.0, 0.3, 2.8, 1.07, C.darkWood, { shadow: false }), box(1.55, 0.2, 1.0, 1.65, 2.8, 1.07, C.darkWood, { shadow: false }));
    for (let i = 0; i < 7; i++) {
      const y = 0.3 + i * 0.4;
      s.push(box(0.15, y - 0.03, 1.07, 1.72, y + 0.03, 1.12, C.deck, { shadow: false }));
    }
    s.push(...lights([0.25, 0.4, 0.97], [1.6, 0.4, 0.97], 6), ...lights([0.25, 1.5, 0.97], [1.6, 1.5, 0.97], 6),
      ...lights([0.25, 2.6, 0.97], [1.6, 2.6, 0.97], 6));
    for (const [x, y] of [[0.65, 0.65], [0.65, 1.5], [0.65, 2.35], [1.3, 1.07], [1.3, 1.93]]) s.push(...table(x, y, z0, C.white, C.darkWood, C.orange));
    s.push(...plant(1.75, 0.3, z0, 0.1, 0.34), ...plant(2.75, 0.55, z0, 0.11, 0.38));
    s.push(...flag(2.375, 1.95, 1.62, 0.45, C.flagRed));
  } else {
    // two-storey flagship with a striped awning and a teal roof
    s.push(box(1.8, 0.6, z0, 2.9, 2.9, 0.92, C.wall));
    s.push(box(1.77, 0.57, 0.92, 2.93, 2.93, 0.98, C.gold));
    s.push(box(1.8, 0.6, 0.98, 2.9, 2.9, 1.78, C.wall));
    s.push(box(1.786, 1.5, z0, 1.8, 2.0, 0.66, C.door));
    s.push(box(1.786, 1.44, 0.66, 1.8, 2.06, 0.7, C.gold));
    s.push(...windows(1.8, 0.6, 2.9, 2.9, z0, 0.92, 2, 4).filter((w) => !(w.verts[0][0] < 1.8 && w.verts[0][1] > 1.2 && w.verts[0][1] < 2.2)));
    s.push(...windows(1.8, 0.6, 2.9, 2.9, 0.98, 1.78, 2, 4));
    s.push(...awning(1.8, 0.75, 2.75, 0.84, 0.42, 0.22, 10, [C.red, C.white]));
    s.push(box(1.766, 1.35, 1.36, 1.78, 2.15, 1.62, { top: C.gold, side: C.gold }));
    s.push(box(1.764, 1.42, 1.4, 1.768, 2.08, 1.58, { top: C.tealDark, side: C.tealDark }, FLAT));
    s.push(box(1.68, 0.48, 1.78, 3.02, 3.02, 1.85, C.gold));
    s.push(hipRoof(1.68, 0.48, 3.02, 3.02, 1.85, 2.45, C.teal));
    s.push(...flag(2.35, 1.17, 2.37, 0.5, C.flagRed), ...flag(2.35, 2.33, 2.37, 0.5, C.flagYellow));
    const spots = [[0.42, 0.5], [0.42, 1.2], [0.42, 1.9], [0.42, 2.6], [1.12, 0.85], [1.12, 1.6], [1.12, 2.35]];
    for (const [x, y] of spots) s.push(...table(x, y, z0, C.white, C.tealDark, C.white));
    s.push(...lamp(0.12, 0.12, z0, 0.9), ...lamp(0.12, 2.88, z0, 0.9), ...lamp(1.62, 0.12, z0, 0.9));
    s.push(...plant(1.6, 0.4, z0, 0.1, 0.36), ...plant(2.75, 0.35, z0, 0.12, 0.4));
  }
  return { size: 3, base, solids: s };
}

// ---- Pool (3x3) -----------------------------------------------------------------------------------

function poolBasin(x0, y0, x1, y1, z0) {
  const r = 0.08;
  return [
    box(x0 - r, y0 - r, z0, x1 + r, y1 + r, z0 + 0.05, { top: C.rim, side: '#D9D3C6' }),
    box(x0, y0, z0 + 0.05, x1, y1, z0 + 0.052, C.water, FLAT),
    box(x0 + 0.15, y0 + (y1 - y0) * 0.3, z0 + 0.052, x0 + 0.5, y0 + (y1 - y0) * 0.3 + 0.04, z0 + 0.053, C.waterLight, FLAT),
    box(x0 + (x1 - x0) * 0.55, y0 + (y1 - y0) * 0.65, z0 + 0.052, x0 + (x1 - x0) * 0.55 + 0.4, y0 + (y1 - y0) * 0.65 + 0.04, z0 + 0.053, C.waterLight, FLAT),
  ];
}

function pool(level) {
  const base = [box(0.05, 0.05, 0, 2.95, 2.95, 0.08, { top: C.stone, side: C.stoneEdge })];
  const s = [];
  const z0 = 0.08;
  const L = (x, y, axis, dir, base = C.white, cushion = C.cushion) => lounger(x, y, axis, dir, base, cushion, z0, 0.9);
  if (level === 1) {
    s.push(...poolBasin(1.25, 0.95, 2.5, 2.4, z0));
    for (const y of [1.0, 1.55, 2.1]) s.push(...L(0.6, y, 'x', -1, C.deck, C.white));
    s.push(...umbrella(0.45, 2.65, z0, [C.straw, C.white]));
    s.push(...plant(2.75, 0.35, z0, 0.1, 0.3));
  } else if (level === 2) {
    s.push(...poolBasin(1.1, 0.8, 2.65, 2.6, z0));
    s.push(box(1.18, 0.7, z0, 1.2, 0.72, 0.38, '#C9CED3'), box(1.34, 0.7, z0, 1.36, 0.72, 0.38, '#C9CED3'));
    for (const y of [0.85, 1.4, 1.95]) s.push(...L(0.5, y, 'x', -1, C.white, C.orange));
    for (const x of [1.55, 2.15]) s.push(...L(x, 0.33, 'y', -1, C.white, C.orange));
    s.push(...umbrella(0.45, 2.55, z0, [C.orange, C.white]), ...umbrella(2.75, 0.35, z0, [C.orange, C.white]));
    s.push(...plant(0.2, 0.2, z0, 0.1, 0.34), ...plant(2.8, 2.8, z0, 0.11, 0.4));
    s.push(...flag(0.2, 2.85, z0, 1.0, C.flagRed));
  } else {
    s.push(...poolBasin(1.0, 0.75, 2.4, 2.4, z0));
    // waterfall rocks and a diving board
    s.push(bush(2.68, 1.05, z0, 0.2, 0.42, C.rock), bush(2.7, 1.55, z0, 0.24, 0.62, '#8A9096'), bush(2.66, 2.05, z0, 0.2, 0.46, C.rock));
    s.push(box(2.42, 1.42, z0 + 0.06, 2.48, 1.7, 0.55, C.water, { flat: true, shadow: false }));
    s.push(box(1.6, 2.48, z0, 1.9, 2.75, 0.22, C.white), box(1.68, 2.05, 0.22, 1.82, 2.75, 0.26, C.cushion));
    // cabana with a teal roof
    s.push(...[[2.5, 2.5], [2.92, 2.5], [2.5, 2.92], [2.92, 2.92]].map(([x, y]) => cbox(x, y, 0.025, 0.025, z0, 0.95, C.white)));
    s.push(box(2.52, 2.52, z0, 2.9, 2.9, 0.2, { top: C.white, side: C.cream }));
    s.push(box(2.42, 2.42, 0.95, 3.0, 3.0, 1.0, C.gold));
    s.push(hipRoof(2.42, 2.42, 3.0, 3.0, 1.0, 1.4, C.teal));
    s.push(...flag(2.71, 2.71, 1.4, 0.45, C.flagRed));
    for (const y of [0.8, 1.32, 1.84, 2.36]) s.push(...L(0.46, y, 'x', -1, C.white, C.teal));
    for (const x of [1.25, 1.75, 2.25]) s.push(...L(x, 0.35, 'y', -1, C.white, C.teal));
    s.push(...umbrella(0.45, 2.75, z0, [C.teal, C.white], 0.8, 0.3));
    s.push(...umbrella(2.75, 0.4, z0, [C.teal, C.white], 0.8, 0.3));
    s.push(...lamp(0.15, 0.15, z0), ...lamp(0.92, 0.15, z0));
    s.push(...palm(2.78, 0.95, z0, 1.2));
  }
  return { size: 3, base, solids: s };
}

// ---- Reception (3x3) ------------------------------------------------------------------------------

function reception(level) {
  const base = [box(0.05, 0.05, 0, 2.95, 2.95, 0.08, { top: C.sand, side: C.sandEdge })];
  const s = [];
  const z0 = 0.08;
  const x0 = 0.95, y0 = 0.75, x1 = 2.75, y1 = 2.75;
  const storey = 0.75;
  const floors = level;
  const roofCol = [null, C.straw, C.terracotta, C.teal][level];
  const trim = [null, C.strawDark, '#B8552E', C.gold][level];
  let z = z0;
  for (let f = 0; f < floors; f++) {
    s.push(box(x0, y0, z, x1, y1, z + storey, C.wall));
    s.push(...windows(x0, y0, x1, y1, z, z + storey, 4, 4).filter((w) => f > 0 || !(w.verts[0][0] < x0 && w.verts[0][1] > 1.35 && w.verts[0][1] < 2.15)));
    z += storey;
    if (f < floors - 1) { s.push(box(x0 - 0.03, y0 - 0.03, z, x1 + 0.03, y1 + 0.03, z + 0.05, level === 3 ? C.gold : '#D8D2C4')); z += 0.05; }
  }
  // entrance
  s.push(box(x0 - 0.014, 1.5, z0, x0, 2.0, 0.6, C.glass));
  // canopy over the door
  const cz = 0.72;
  const canopy = [null, C.strawDark, C.teal, C.teal][level];
  for (const y of [1.4, 2.1]) s.push(cbox(0.4, y, 0.025, 0.025, z0, cz, '#C9CED3'));
  s.push(box(0.32, 1.32, cz, x0, 2.18, cz + 0.06, canopy));
  if (level > 1) s.push(box(0.3, 1.45, cz + 0.06, 0.34, 2.05, cz + 0.2, level === 3 ? C.gold : '#1F3F7A'));
  s.push(box(0.4, 1.4, z0, x0, 2.1, z0 + 0.01, C.cream, FLAT));
  // roof
  s.push(box(x0 - 0.12, y0 - 0.12, z, x1 + 0.12, y1 + 0.12, z + 0.06, trim));
  s.push(hipRoof(x0 - 0.12, y0 - 0.12, x1 + 0.12, y1 + 0.12, z + 0.06, z + 0.62, roofCol));
  const top = z + 0.62;
  // lounge chairs in front (3 / 5 / 7)
  const n = [0, 3, 5, 7][level];
  for (let i = 0; i < n; i++) {
    const cx = n === 3 ? 1.3 + i * 0.5 : 1.05 + (i * 1.6) / (n - 1);
    s.push(cbox(cx, 0.32, 0.09, 0.09, z0, z0 + 0.14, { top: C.cushion, side: C.white }));
    s.push(cbox(cx, 0.21, 0.09, 0.02, z0 + 0.14, z0 + 0.3, C.white));
  }
  s.push(...plant(0.25, 1.15, z0, 0.1, 0.32), ...plant(0.25, 2.4, z0, 0.1, 0.32));
  if (level >= 2) {
    s.push(...flag(0.2, 0.2, z0, 1.25, C.flagRed), ...flag(0.2, 2.8, z0, 1.25, C.flagYellow));
    s.push(...plant(2.85, 0.25, z0, 0.1, 0.34));
  }
  if (level === 3) {
    s.push(...flag(2.8, 0.2, z0, 1.25, C.flagRed));
    // rooftop sign
    s.push(cbox(1.85, 1.75, 0.03, 0.4, top - 0.25, top + 0.12, C.gold));
    s.push(box(1.81, 1.4, top - 0.2, 1.82, 2.1, top + 0.07, { top: C.tealDark, side: C.tealDark, x: C.tealDark }, FLAT));
    s.push(cbox(0.7, 0.3, 0.3, 0.07, z0, z0 + 0.14, C.plantDark), cbox(2.7, 2.9, 0.07, 0.07, z0, z0 + 0.14, C.plantDark));
    s.push(...lamp(0.15, 1.0, z0, 0.8), ...lamp(0.15, 2.6, z0, 0.8));
  }
  return { size: 3, base, solids: s };
}

// ---- Bungalows (3x3) ------------------------------------------------------------------------------

function hut(cx, cy, roof, extra = {}) {
  const h = 0.3, w = 0.22, zf = 0.26;
  const s = [];
  for (const [dx, dy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) s.push(cbox(cx + dx * (h - 0.04), cy + dy * (h - 0.04), 0.03, 0.03, 0, zf, C.post));
  s.push(cbox(cx, cy, h, h, zf, zf + 0.06, { top: C.deck, side: C.deckEdge }));
  s.push(cbox(cx, cy, w, w, zf + 0.06, zf + 0.5, C.wallWood));
  s.push(box(cx - w - 0.012, cy - 0.06, zf + 0.06, cx - w, cy + 0.08, zf + 0.4, C.door));
  s.push(box(cx - 0.08, cy - w - 0.012, zf + 0.2, cx + 0.08, cy - w, zf + 0.38, C.window));
  s.push(cbox(cx, cy, w + 0.1, w + 0.08, zf + 0.5, zf + 0.54, shade(roof, 0.8)));
  s.push(gableRoof(cx - w - 0.1, cy - w - 0.08, cx + w + 0.1, cy + w + 0.08, zf + 0.54, zf + 0.92, 'x', roof, C.wallWood));
  if (extra.flag) s.push(...flag(cx + w, cy, zf + 0.92 - 0.2, 0.55, extra.flag, { len: 0.22 }));
  if (extra.plant) s.push(...plant(cx - h + 0.06, cy + h - 0.06, zf + 0.06, 0.05, 0.16));
  return s;
}

function bungalows(level) {
  const s = [];
  const roof = [null, C.straw, C.terracotta, C.teal][level];
  const spots = {
    1: [[2.45, 2.45], [0.55, 2.45], [2.45, 0.55]],
    2: [[2.45, 2.45], [0.55, 2.45], [2.45, 0.55], [1.5, 2.45], [2.45, 1.5]],
    3: [[2.45, 2.45], [0.55, 2.45], [2.45, 0.55], [1.5, 2.45], [2.45, 1.5], [0.55, 1.5], [1.5, 0.55]],
  }[level];
  spots.forEach(([x, y], i) => s.push(...hut(x, y, roof, {
    flag: level === 3 && (i === 0 || i === 2 || i === 1) ? [C.flagRed, C.flagYellow, C.flagRed][i] : level === 2 && i === 0 ? C.flagRed : null,
    plant: level >= 2,
  })));
  // central deck and the landing at the front corner
  const zd = 0.2;
  s.push(box(0.95, 0.95, zd, 2.05, 2.05, zd + 0.06, { top: C.deck, side: C.deckEdge }));
  for (const [x, y] of [[1.0, 1.0], [2.0, 1.0], [1.0, 2.0], [2.0, 2.0]]) s.push(cbox(x, y, 0.03, 0.03, 0, zd, C.post));
  // two boardwalk arms from the deck towards the front
  s.push(box(0.12, 0.93, zd, 0.95, 1.17, zd + 0.05, { top: C.deck, side: C.deckEdge }));
  s.push(box(0.93, 0.12, zd, 1.17, 0.95, zd + 0.05, { top: C.deck, side: C.deckEdge }));
  for (const [x, y] of [[0.18, 0.96], [0.18, 1.14], [0.55, 0.96], [0.96, 0.18], [1.14, 0.18], [0.96, 0.55]]) s.push(cbox(x, y, 0.025, 0.025, 0, zd, C.post));
  const zt = zd + 0.06;
  const umbrellaCols = [null, [C.orange, C.white], [C.orange, C.white], [C.teal, C.white]][level];
  s.push(...umbrella(1.5, 1.5, zt, umbrellaCols, 0.7, 0.32));
  s.push(...lounger(1.2, 1.25, 'x', -1, C.white, C.white, zt, 0.85), ...lounger(1.25, 1.75, 'y', 1, C.white, C.white, zt, 0.85));
  if (level === 3) {
    s.push(...torch(0.2, 1.05, zd + 0.05, 0.55), ...torch(1.05, 0.2, zd + 0.05, 0.55), ...torch(1.9, 1.1, zt, 0.55));
    s.push(...lounger(1.8, 1.8, 'x', 1, C.white, C.cushion, zt, 0.85));
  }
  return { size: 3, base: [], solids: s };
}

export const BUILDINGS = {
  BeachBar: { size: 2, model: beachBar, id: 'beach_bar' },
  Restaurant: { size: 3, model: restaurant, id: 'restaurant' },
  Pool: { size: 3, model: pool, id: 'pool' },
  Reception: { size: 3, model: reception, id: 'reception' },
  Bungalows: { size: 3, model: bungalows, id: 'bungalows' },
};
