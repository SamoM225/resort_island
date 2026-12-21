// Tiny flat-shaded isometric renderer for the Resort Empire building sprites.
//
// World: x, y in grid cells (footprint 0..N), z in world units (1 unit = 78.4 px, the true height of a
// cell side in a 2:1 dimetric view). Screen: Unity's isometric Grid with Cell Size (1, 0.5) at 128 PPU,
// so +x goes up-right (64, 32 px) and +y goes up-left (-64, 32 px). The viewer looks from low x + y, above.
//
// A model is a list of convex solids (boxes, roofs, cones ...). Each solid draws its faces that face the
// viewer, shaded by a fixed light from the top-left. Solids are ordered back to front by separating planes
// of their bounding boxes (they must not intersect). Shadows fall to the right on the ground (z = 0) and on
// the top of the base slab.

export const CELL_W = 64;   // px per cell along screen x
export const CELL_H = 32;   // px per cell along screen y
export const ZU = 78.4;     // px per world unit of height

const VIEW = norm([-0.6124, -0.6124, 0.5]);
const LIGHT = norm([-0.55, 0.3, 1.0]);
const SHADOW_DIR = [0.24, -0.5];          // ground offset per unit of height (falls to the right)
const SHADOW_COLOR = '#46557a';
const SHADOW_OPACITY = 0.3;

function norm(v) { const l = Math.hypot(...v); return v.map((c) => c / l); }
function sub(a, b) { return [a[0] - b[0], a[1] - b[1], a[2] - b[2]]; }
function dot(a, b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }

export function project([x, y, z]) {
  return [(x - y) * CELL_W, -((x + y) * CELL_H + z * ZU)];
}

// ---- colour ----------------------------------------------------------------------------------------

function hexToRgb(hex) {
  const h = hex.replace('#', '');
  return [0, 2, 4].map((i) => parseInt(h.slice(i, i + 2), 16));
}
function rgbToHex(rgb) {
  return '#' + rgb.map((c) => Math.max(0, Math.min(255, Math.round(c))).toString(16).padStart(2, '0')).join('');
}
export function shade(hex, k) {
  return rgbToHex(hexToRgb(hex).map((c) => c * k));
}
export function mix(a, b, t) {
  const A = hexToRgb(a), B = hexToRgb(b);
  return rgbToHex(A.map((c, i) => c + (B[i] - c) * t));
}

function lightFactor(n) {
  const d = Math.max(0, dot(n, LIGHT));
  const top = dot([0, 0, 1], LIGHT);
  return 0.6 + 0.4 * Math.min(1, d / top);
}

// ---- solids ----------------------------------------------------------------------------------------

/** A convex solid: vertices and faces (vertex index loops, each with a colour). */
export function solid(verts, faces, opts = {}) {
  return { verts, faces, shadow: opts.shadow !== false, flat: !!opts.flat, tag: opts.tag };
}

/** Axis-aligned box. colors: a colour, or {top, side, x, y} (x = the ±x faces, y = the ±y faces). */
export function box(x0, y0, z0, x1, y1, z1, colors, opts = {}) {
  const c = typeof colors === 'string' ? { top: colors, side: colors } : colors;
  const top = c.top ?? c.side, sx = c.x ?? c.side ?? top, sy = c.y ?? c.side ?? top;
  const v = [
    [x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0],
    [x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1],
  ];
  return solid(v, [
    { idx: [4, 5, 6, 7], color: top },
    { idx: [0, 3, 2, 1], color: c.bottom ?? top },
    { idx: [0, 1, 5, 4], color: sy },   // -y
    { idx: [2, 3, 7, 6], color: sy },   // +y
    { idx: [3, 0, 4, 7], color: sx },   // -x
    { idx: [1, 2, 6, 5], color: sx },   // +x
  ], opts);
}

/** Box centred at (cx, cy) with half sizes. */
export function cbox(cx, cy, hx, hy, z0, z1, colors, opts) {
  return box(cx - hx, cy - hy, z0, cx + hx, cy + hy, z1, colors, opts);
}

/** n-gon prism (a low-poly cylinder). */
export function prism(cx, cy, r, z0, z1, color, n = 8, opts = {}) {
  const v = [];
  for (let i = 0; i < n; i++) {
    const a = (Math.PI * 2 * i) / n + Math.PI / n;
    v.push([cx + Math.cos(a) * r, cy + Math.sin(a) * r, z0]);
  }
  for (let i = 0; i < n; i++) v.push([v[i][0], v[i][1], z1]);
  const faces = [
    { idx: [...Array(n).keys()].map((i) => n + i), color: opts.top ?? color },
    { idx: [...Array(n).keys()].reverse(), color },
  ];
  for (let i = 0; i < n; i++) {
    const j = (i + 1) % n;
    faces.push({ idx: [i, j, n + j, n + i], color });
  }
  return solid(v, faces, opts);
}

/** n-gon pyramid (umbrella canopy, cone roof). colors: one colour or a list cycled over the sides. */
export function cone(cx, cy, r, z0, z1, colors, n = 8, opts = {}) {
  const list = Array.isArray(colors) ? colors : [colors];
  const v = [];
  for (let i = 0; i < n; i++) {
    const a = (Math.PI * 2 * i) / n + (opts.phase ?? Math.PI / n);
    v.push([cx + Math.cos(a) * r, cy + Math.sin(a) * r, z0]);
  }
  v.push([cx, cy, z1]);
  const faces = [{ idx: [...Array(n).keys()].reverse(), color: opts.under ?? shade(list[0], 0.7) }];
  for (let i = 0; i < n; i++) faces.push({ idx: [i, (i + 1) % n, n], color: list[i % list.length] });
  return solid(v, faces, opts);
}

/** Two cones base to base: a low-poly bush / tree crown. */
export function bush(cx, cy, z0, r, h, color, opts = {}) {
  const n = 6, mid = z0 + h * 0.45;
  const v = [[cx, cy, z0]];
  for (let i = 0; i < n; i++) {
    const a = (Math.PI * 2 * i) / n + 0.3;
    v.push([cx + Math.cos(a) * r, cy + Math.sin(a) * r, mid]);
  }
  v.push([cx, cy, z0 + h]);
  const faces = [];
  for (let i = 0; i < n; i++) {
    const a = 1 + i, b = 1 + ((i + 1) % n);
    faces.push({ idx: [0, b, a], color });
    faces.push({ idx: [a, b, n + 1], color: mix(color, '#ffffff', 0.08) });
  }
  return solid(v, faces, opts);
}

/** Hip roof over the rectangle (pyramid when square), eaves at z0, ridge/apex at z1. */
export function hipRoof(x0, y0, x1, y1, z0, z1, color, opts = {}) {
  const w = x1 - x0, d = y1 - y0, cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
  let r0, r1;
  if (Math.abs(w - d) < 1e-6) { r0 = r1 = [cx, cy, z1]; }
  else if (w > d) { r0 = [x0 + d / 2, cy, z1]; r1 = [x1 - d / 2, cy, z1]; }
  else { r0 = [cx, y0 + w / 2, z1]; r1 = [cx, y1 - w / 2, z1]; }
  const v = [[x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0], r0, r1];
  const faces = [{ idx: [0, 3, 2, 1], color: shade(color, 0.6) }];
  if (w >= d) {
    faces.push({ idx: [0, 1, 5, 4], color }, { idx: [2, 3, 4, 5], color },
      { idx: [3, 0, 4], color }, { idx: [1, 2, 5], color });
  } else {
    faces.push({ idx: [3, 0, 4, 5], color }, { idx: [1, 2, 5, 4], color },
      { idx: [0, 1, 4], color }, { idx: [2, 3, 5], color });
  }
  return solid(v, faces, opts);
}

/** Gable roof, ridge along 'x' or 'y'. Gable ends get gableColor (wall colour). */
export function gableRoof(x0, y0, x1, y1, z0, z1, axis, color, gableColor, opts = {}) {
  let v, faces;
  if (axis === 'x') {
    const cy = (y0 + y1) / 2;
    v = [[x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0], [x0, cy, z1], [x1, cy, z1]];
    faces = [
      { idx: [0, 3, 2, 1], color: shade(color, 0.6) },
      { idx: [0, 1, 5, 4], color }, { idx: [2, 3, 4, 5], color },
      { idx: [3, 0, 4], color: gableColor ?? color }, { idx: [1, 2, 5], color: gableColor ?? color },
    ];
  } else {
    const cx = (x0 + x1) / 2;
    v = [[x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0], [cx, y0, z1], [cx, y1, z1]];
    faces = [
      { idx: [0, 3, 2, 1], color: shade(color, 0.6) },
      { idx: [3, 0, 4, 5], color }, { idx: [1, 2, 5, 4], color },
      { idx: [0, 1, 4], color: gableColor ?? color }, { idx: [2, 3, 5], color: gableColor ?? color },
    ];
  }
  return solid(v, faces, opts);
}

/** Truncated pyramid: base rectangle at z0, top inset by `inset` at z1 (two-tier roofs, plinths). */
export function frustum(x0, y0, x1, y1, z0, z1, inset, color, opts = {}) {
  const v = [
    [x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0],
    [x0 + inset, y0 + inset, z1], [x1 - inset, y0 + inset, z1], [x1 - inset, y1 - inset, z1], [x0 + inset, y1 - inset, z1],
  ];
  return solid(v, [
    { idx: [4, 5, 6, 7], color: opts.top ?? color },
    { idx: [0, 3, 2, 1], color: shade(color, 0.6) },
    { idx: [0, 1, 5, 4], color }, { idx: [2, 3, 7, 6], color },
    { idx: [3, 0, 4, 7], color }, { idx: [1, 2, 6, 5], color },
  ], opts);
}

/**
 * A sun lounger lying along `axis` ('x' or 'y'), head towards `dir` (+1/-1), centred at (cx, cy).
 * Returns several solids: legs/base, mattress, tilted backrest.
 */
export function lounger(cx, cy, axis, dir, base, cushion, z0, scale = 1) {
  const L = 0.5 * scale, W = 0.17 * scale, H = 0.1;
  const along = (a, b) => (axis === 'x' ? [a, b] : [b, a]);
  const out = [];
  const [hx, hy] = along(L / 2, W / 2);
  out.push(box(cx - hx, cy - hy, z0 + 0.02, cx + hx, cy + hy, z0 + H, { top: cushion, side: base }));
  // backrest: a wedge over the head end
  const t = 0.16 * scale;
  const hd = dir * (L / 2);
  const p = (a, b, z) => (axis === 'x' ? [cx + a, cy + b, z] : [cx + b, cy + a, z]);
  const a0 = hd - dir * t, a1 = hd;
  const w = W / 2;
  const zb = z0 + H, zt = z0 + H + 0.18 * scale;
  const v = [p(a0, -w, zb), p(a1, -w, zb), p(a1, w, zb), p(a0, w, zb), p(a1, -w, zt), p(a1, w, zt)];
  // faces: bottom, slope (a0 edge to top), back (vertical at a1), two triangles
  out.push(solid(v, [
    { idx: [0, 1, 2, 3], color: cushion },
    { idx: [0, 3, 5, 4], color: cushion },
    { idx: [1, 4, 5, 2], color: base },
    { idx: [0, 4, 1], color: base },
    { idx: [3, 2, 5], color: base },
  ]));
  return out;
}

// ---- transforms ------------------------------------------------------------------------------------

/** Turns the model by 90° steps around the footprint centre: R0 → R1 moves the -x side to +y. */
export function rotate(solids, n, size) {
  const k = ((n % 4) + 4) % 4;
  return solids.map((s) => ({
    ...s,
    verts: s.verts.map(([x, y, z]) => {
      for (let i = 0; i < k; i++) [x, y] = [y, size - x];
      return [x, y, z];
    }),
  }));
}

// ---- rendering -------------------------------------------------------------------------------------

function bounds3(s) {
  const min = [Infinity, Infinity, Infinity], max = [-Infinity, -Infinity, -Infinity];
  for (const v of s.verts) for (let i = 0; i < 3; i++) { min[i] = Math.min(min[i], v[i]); max[i] = Math.max(max[i], v[i]); }
  return { min, max };
}

function faceNormal(verts, idx) {
  // Newell's method
  let n = [0, 0, 0];
  for (let i = 0; i < idx.length; i++) {
    const a = verts[idx[i]], b = verts[idx[(i + 1) % idx.length]];
    n[0] += (a[1] - b[1]) * (a[2] + b[2]);
    n[1] += (a[2] - b[2]) * (a[0] + b[0]);
    n[2] += (a[0] - b[0]) * (a[1] + b[1]);
  }
  const l = Math.hypot(...n);
  return l < 1e-12 ? null : n.map((c) => c / l);
}

function centroid(points) {
  const c = [0, 0, 0];
  for (const p of points) for (let i = 0; i < 3; i++) c[i] += p[i] / points.length;
  return c;
}

/** World normals face the viewer in world units; z is scaled so slopes shade correctly. */
function visibleFaces(s) {
  const center = centroid(s.verts);
  const out = [];
  for (const f of s.faces) {
    const pts = f.idx.map((i) => s.verts[i]);
    let n = faceNormal(s.verts, f.idx);
    if (!n) continue;
    const fc = centroid(pts);
    if (dot(n, sub(fc, center)) < 0) n = n.map((c) => -c);
    if (dot(n, VIEW) <= 1e-4) continue;
    out.push({ pts, color: f.color, n });
  }
  return out;
}

function screenBox(s) {
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  for (const v of s.verts) {
    const [x, y] = project(v);
    x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y);
  }
  return { x0, y0, x1, y1 };
}

/** Back-to-front order by separating planes (x, y: farther = larger; z: lower first). */
function sortSolids(solids) {
  const eps = 1e-6;
  const info = solids.map((s) => ({ s, b: bounds3(s), sb: screenBox(s) }));
  const n = info.length;
  const before = info.map(() => []);
  const indeg = new Array(n).fill(0);
  const behind = (A, B) =>
    A.b.min[0] >= B.b.max[0] - eps || A.b.min[1] >= B.b.max[1] - eps || A.b.max[2] <= B.b.min[2] + eps;
  for (let i = 0; i < n; i++) for (let j = i + 1; j < n; j++) {
    const A = info[i], B = info[j];
    if (A.sb.x1 <= B.sb.x0 || B.sb.x1 <= A.sb.x0 || A.sb.y1 <= B.sb.y0 || B.sb.y1 <= A.sb.y0) continue;
    const ab = behind(A, B), ba = behind(B, A);
    if (ab && !ba) { before[i].push(j); indeg[j]++; }
    else if (ba && !ab) { before[j].push(i); indeg[i]++; }
  }
  const depth = (k) => {
    const { min, max } = info[k].b;
    return -((min[0] + max[0]) / 2 + (min[1] + max[1]) / 2) + ((min[2] + max[2]) / 2) * 0.01;
  };
  const order = [];
  const done = new Array(n).fill(false);
  for (let step = 0; step < n; step++) {
    let pick = -1;
    for (let k = 0; k < n; k++) if (!done[k] && indeg[k] === 0 && (pick < 0 || depth(k) < depth(pick))) pick = k;
    if (pick < 0) { // a cycle (intersecting solids): take the farthest
      for (let k = 0; k < n; k++) if (!done[k] && (pick < 0 || depth(k) < depth(pick))) pick = k;
    }
    done[pick] = true;
    order.push(info[pick].s);
    for (const j of before[pick]) indeg[j]--;
  }
  return order;
}

function hull(points) {
  const pts = points.slice().sort((a, b) => a[0] - b[0] || a[1] - b[1]);
  if (pts.length < 3) return pts;
  const cross = (o, a, b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
  const lower = [], upper = [];
  for (const p of pts) { while (lower.length >= 2 && cross(lower[lower.length - 2], lower[lower.length - 1], p) <= 0) lower.pop(); lower.push(p); }
  for (const p of pts.reverse()) { while (upper.length >= 2 && cross(upper[upper.length - 2], upper[upper.length - 1], p) <= 0) upper.pop(); upper.push(p); }
  upper.pop(); lower.pop();
  return lower.concat(upper);
}

function shadowPolygon(s, planeZ) {
  const pts = [];
  for (const [x, y, z] of s.verts) {
    const h = Math.max(0, z - planeZ);
    pts.push(project([x + SHADOW_DIR[0] * h, y + SHADOW_DIR[1] * h, planeZ]));
  }
  return hull(pts);
}

const fmt = (n) => (Math.round(n * 10) / 10).toString();
const poly = (pts, attrs) => `<polygon points="${pts.map(([x, y]) => fmt(x) + ',' + fmt(y)).join(' ')}" ${attrs}/>`;

/**
 * Renders a model. `base` is the slab the building stands on (drawn first, receives shadows on its top).
 * Returns { svg (a <g> in projected coordinates, pivot = (0,0) = footprint centre at water level shifted
 * by -centre), bounds }.
 */
let clipCount = 0;
export function render({ base, solids, size }) {
  const c = size / 2;
  const pivot = project([c, c, 0]);
  const shift = ([x, y]) => [x - pivot[0], y - pivot[1]];
  const parts = [];
  const all = [...(base ?? []), ...solids];
  const pts = [];

  // ground shadows (z = 0)
  const ground = [];
  for (const s of all) if (s.shadow && bounds3(s).max[2] > 0.02) ground.push(shadowPolygon(s, 0).map(shift));
  parts.push(`<g fill="${SHADOW_COLOR}" opacity="${SHADOW_OPACITY}">${ground.map((p) => poly(p, '')).join('')}</g>`);
  ground.forEach((p) => pts.push(...p));

  const drawSolid = (s) => {
    for (const f of visibleFaces(s)) {
      const col = s.flat ? f.color : shade(f.color, lightFactor(f.n));
      const p2 = f.pts.map(project).map(shift);
      pts.push(...p2);
      parts.push(poly(p2, `fill="${col}" stroke="${col}" stroke-width="0.7" stroke-linejoin="round"`));
    }
  };

  // the base slab, then shadows of everything standing on it, clipped to its top
  let clipId = null;
  if (base && base.length) {
    for (const s of sortSolids(base)) drawSolid(s);
    const topZ = Math.max(...base.map((s) => bounds3(s).max[2]));
    const tops = base.filter((s) => Math.abs(bounds3(s).max[2] - topZ) < 1e-6);
    clipId = 'clip' + (++clipCount);
    const clipPolys = tops.map((s) => {
      const b = bounds3(s);
      return [[b.min[0], b.min[1], topZ], [b.max[0], b.min[1], topZ], [b.max[0], b.max[1], topZ], [b.min[0], b.max[1], topZ]]
        .map(project).map(shift);
    });
    const onTop = [];
    for (const s of solids) {
      if (!s.shadow) continue;
      const b = bounds3(s);
      if (b.max[2] <= topZ + 0.02 || b.min[2] < topZ - 0.05 || b.max[2] > topZ + 0.9) continue;
      onTop.push(shadowPolygon(s, topZ).map(shift));
    }
    parts.push(`<clipPath id="${clipId}">${clipPolys.map((p) => poly(p, '')).join('')}</clipPath>`);
    parts.push(`<g clip-path="url(#${clipId})" fill="${SHADOW_COLOR}" opacity="${SHADOW_OPACITY}">${onTop.map((p) => poly(p, '')).join('')}</g>`);
  }

  for (const s of sortSolids(solids)) drawSolid(s);

  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  for (const [x, y] of pts) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y); y1 = Math.max(y1, y); }
  return { svg: parts.join('\n'), bounds: { x0, y0, x1, y1 } };
}
