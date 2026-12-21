// Renders the building level sprite sheets.
//
//   node tools/building_sprites/build.mjs <outDir> [Building ...]
//
// For each building it writes <outDir>/<Building>.html (an SVG sheet: rows Lv1, Lv2, Lv3 from the top,
// columns R0..R3), <outDir>/<Building>.png (rendered by headless Chrome/Edge, transparent background) and
// <outDir>/<Building>.layout.json (the Unity rects, bottom-left origin, and the normalized pivots, which sit
// on the footprint centre at water level). apply.mjs copies the PNGs into the project and updates the
// .meta files and SpriteCatalog.json.

import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { pathToFileURL } from 'node:url';
import { render, rotate } from './engine.mjs';
import { BUILDINGS } from './models.mjs';

const GAP = 4;          // px between cells
const PAD = 2;          // px of transparent margin around each sprite

const BROWSERS = [
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  '/usr/bin/google-chrome', '/usr/bin/chromium',
  '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
];

export function renderCell(name, level, rot) {
  const def = BUILDINGS[name];
  const m = def.model(level);
  const r = render({ base: rotate(m.base, rot, m.size), solids: rotate(m.solids, rot, m.size), size: m.size });
  const left = Math.floor(r.bounds.x0) - PAD, top = Math.floor(r.bounds.y0) - PAD;
  const right = Math.ceil(r.bounds.x1) + PAD, bottom = Math.ceil(r.bounds.y1) + PAD;
  return { svg: r.svg, left, top, w: right - left, h: bottom - top };
}

export function buildSheet(name) {
  const rows = [1, 2, 3].map((level) => [0, 1, 2, 3].map((rot) => ({ level, rot, ...renderCell(name, level, rot) })));
  const rowH = rows.map((row) => Math.max(...row.map((c) => c.h)));
  const colW = [0, 1, 2, 3].map((i) => Math.max(...rows.map((row) => row[i].w)));
  const W = colW.reduce((a, b) => a + b, 0) + GAP * 5;
  const H = rowH.reduce((a, b) => a + b, 0) + GAP * 4;
  const parts = [], sprites = [];
  let yTop = GAP;
  rows.forEach((row, ri) => {
    let x = GAP;
    row.forEach((c, ci) => {
      // bottom-align every cell in its row so the rows read evenly
      const cy = yTop + rowH[ri] - c.h;
      parts.push(`<g transform="translate(${x - c.left},${cy - c.top})">${c.svg}</g>`);
      sprites.push({
        sprite: `${name}_Lv${c.level}_R${c.rot}`, level: c.level, rotation: c.rot,
        rect: { x, y: H - (cy + c.h), width: c.w, height: c.h },
        pivot: { x: round5(-c.left / c.w), y: round5(c.h + c.top) / c.h },
      });
      x += colW[ci] + GAP;
    });
    yTop += rowH[ri] + GAP;
  });
  for (const s of sprites) s.pivot.y = round5(s.pivot.y);
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}" viewBox="0 0 ${W} ${H}" shape-rendering="geometricPrecision">${parts.join('\n')}</svg>`;
  return { name, W, H, svg, sprites };
}

function round5(v) { return Math.round(v * 100000) / 100000; }

function findBrowser() {
  const p = BROWSERS.find((b) => fs.existsSync(b));
  if (!p) throw new Error('No Chrome/Edge found for the headless render.');
  return p;
}

export function screenshot(htmlPath, pngPath, W, H) {
  const browser = findBrowser();
  const profile = fs.mkdtempSync(path.join(path.dirname(pngPath), '.chrome-'));
  execFileSync(browser, [
    '--headless=new', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1',
    '--default-background-color=00000000', `--user-data-dir=${profile}`,
    `--window-size=${W},${H}`, `--screenshot=${pngPath}`, pathToFileURL(htmlPath).href,
  ], { stdio: 'ignore', timeout: 120000 });
  try { fs.rmSync(profile, { recursive: true, force: true }); } catch { /* the browser may still hold it */ }
}

const page = (svg) => `<!doctype html><html><head><meta charset="utf-8"><style>html,body{margin:0;padding:0;background:transparent;overflow:hidden}svg{display:block}</style></head><body>${svg}</body></html>`;

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  const out = path.resolve(process.argv[2] ?? 'out');
  const names = process.argv.slice(3).length ? process.argv.slice(3) : Object.keys(BUILDINGS);
  fs.mkdirSync(out, { recursive: true });
  for (const name of names) {
    const sheet = buildSheet(name);
    const html = path.join(out, `${name}.html`);
    fs.writeFileSync(html, page(sheet.svg));
    fs.writeFileSync(path.join(out, `${name}.svg`), sheet.svg);
    screenshot(html, path.join(out, `${name}.png`), sheet.W, sheet.H);
    fs.writeFileSync(path.join(out, `${name}.layout.json`), JSON.stringify({ name, size: [sheet.W, sheet.H], footprint: BUILDINGS[name].size, id: BUILDINGS[name].id, sprites: sheet.sprites }, null, 1));
    console.log(`${name}: ${sheet.W}x${sheet.H}`);
  }
}
