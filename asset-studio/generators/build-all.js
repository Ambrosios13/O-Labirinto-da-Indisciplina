import { fileURLToPath } from 'node:url';
import { buildCorridor, MODULES } from './corridor.js';
import { buildCave, buildArena, buildPortal, buildLamp } from './rooms.js';
import { buildRastejante, buildWeapon } from './creatures.js';
import { buildWarden, buildSword } from './warden.js';
import { buildCompanion } from './companion.js';
import { buildHero, buildSkeleton } from './hero.js';
import { buildProps } from './props.js';
import { buildBosses } from './bosses.js';
import { buildTextures } from './textures.js';
import { exportGlb } from '../exporters/export-glb.js';

const output = fileURLToPath(new URL('../../game/assets/models/', import.meta.url));

const assets = [buildCave(7), buildArena(11), buildPortal(3), buildLamp(5), ...buildRastejante(), buildWeapon(), ...buildProps(), ...buildWarden(), buildSword(), ...buildCompanion(), ...buildHero(), ...buildSkeleton(), ...buildBosses()];
let seed = 100;
for (const [name, mask] of Object.entries(MODULES)) {
  // Duas variantes de cada módulo reduzem a repetição visual.
  for (const variant of ['a', 'b']) assets.push(buildCorridor(`${name}_${variant}`, mask, seed++));
}

await buildTextures(fileURLToPath(new URL('../../game/assets/textures/', import.meta.url)));

for (const asset of assets) {
  await exportGlb(asset, `${output}${asset.name}.glb`);
  console.log(`${asset.name.padEnd(24)} ${asset.geometry.getAttribute('position').count / 3} triângulos`);
}
