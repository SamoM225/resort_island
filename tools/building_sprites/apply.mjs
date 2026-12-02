// Copies the rendered sheets into the project and points the sprites at their new rects.
//
//   node tools/building_sprites/apply.mjs <outDir> [Building ...]
//
// Sprite names, spriteIDs and internalIDs stay as they are (the BuildingConfig assets reference the sprites
// by them); only each sprite's rect and pivot change in the .png.meta, and SpriteCatalog.json gets the new
// sheet size, rects and pivots.

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const SPRITES = path.join(ROOT, 'frontend/Assets/ResortEmpire/Sprites/Buildings');
const CATALOG = path.join(ROOT, 'frontend/Assets/ResortEmpire/Data/SpriteCatalog.json');

const out = path.resolve(process.argv[2] ?? 'out');
const names = process.argv.slice(3).length ? process.argv.slice(3) : ['BeachBar', 'Restaurant', 'Pool', 'Reception', 'Bungalows'];
const catalog = JSON.parse(fs.readFileSync(CATALOG, 'utf8'));
const fix6 = (v) => v.toFixed(6);

for (const name of names) {
  const layout = JSON.parse(fs.readFileSync(path.join(out, `${name}.layout.json`), 'utf8'));
  fs.copyFileSync(path.join(out, `${name}.png`), path.join(SPRITES, `${name}.png`));

  const metaPath = path.join(SPRITES, `${name}.png.meta`);
  let meta = fs.readFileSync(metaPath, 'utf8');
  for (const s of layout.sprites) {
    const re = new RegExp(
      `(name: ${s.sprite}\\r?\\n\\s+rect:\\r?\\n\\s+serializedVersion: 2\\r?\\n\\s+x: )\\d+(\\r?\\n\\s+y: )\\d+(\\r?\\n\\s+width: )\\d+(\\r?\\n\\s+height: )\\d+` +
      `(\\r?\\n\\s+alignment: \\d+\\r?\\n\\s+pivot: )\\{x: [-\\d.e]+, y: [-\\d.e]+\\}`);
    if (!re.test(meta)) throw new Error(`${name}.png.meta: sprite ${s.sprite} not found`);
    meta = meta.replace(re, `$1${s.rect.x}$2${s.rect.y}$3${s.rect.width}$4${s.rect.height}$5{x: ${fix6(s.pivot.x)}, y: ${fix6(s.pivot.y)}}`);
  }
  fs.writeFileSync(metaPath, meta);

  const sheet = catalog.sheets.find((sh) => sh.path === `Assets/ResortEmpire/Sprites/Buildings/${name}.png`);
  if (!sheet) throw new Error(`SpriteCatalog.json has no sheet for ${name}`);
  sheet.size = layout.size;
  for (const s of layout.sprites) {
    const entry = sheet.sprites.find((e) => e.sprite === s.sprite);
    if (!entry) throw new Error(`SpriteCatalog.json has no sprite ${s.sprite}`);
    entry.rectPx = [s.rect.x, s.rect.y, s.rect.width, s.rect.height];
    entry.pivot = [s.pivot.x, s.pivot.y];
  }
  console.log(`${name}: ${layout.size.join('x')}, ${layout.sprites.length} sprites`);
}
// keep the file's line endings (the checkout may use CRLF)
const original = fs.readFileSync(CATALOG, 'utf8');
const eol = original.includes('\r\n') ? '\r\n' : '\n';
const text = JSON.stringify(catalog, null, 1).replace(/\n/g, eol);
fs.writeFileSync(CATALOG, text + (/\r?\n$/.test(original) ? eol : ''));
