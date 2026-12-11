import * as THREE from 'three';
import { MeshBuilder } from './lib/mesh-builder.js';
import { colors } from '../materials/palette.js';

const OPENING_HALF = 2.5, OPENING_HEIGHT = 5;
const v3 = (x, y, z) => new THREE.Vector3(x, y, z);
const UP = v3(0, 1, 0);

/** Casca de uma sala quadrada com cantos chanfrados e uma abertura de 5 m em cada lado. */
function roomShell(builder, { size, height, chamfer, wallColor, depth }) {
  const half = size / 2;
  const straight = half - chamfer;
  for (let quarter = 0; quarter < 4; quarter++) {
    const turn = (p) => p.clone().applyAxisAngle(UP, -quarter * Math.PI / 2).round3();
    const wall = (from, along, inward, y0 = 0, y1 = height) => {
      const origin = turn(from); origin.y = y0;
      builder.rockSurface({ origin, u: turn(along), v: v3(0, y1 - y0, 0), inward: turn(inward).normalize(), depth, color: wallColor, cell: 1.6 });
    };
    const side = straight - OPENING_HALF;
    wall(v3(-straight, 0, -half), v3(side, 0, 0), v3(0, 0, 1));
    wall(v3(OPENING_HALF, 0, -half), v3(side, 0, 0), v3(0, 0, 1));
    wall(v3(-OPENING_HALF, 0, -half), v3(OPENING_HALF * 2, 0, 0), v3(0, 0, 1), OPENING_HEIGHT, height);
    wall(v3(straight, 0, -half), v3(chamfer, 0, chamfer), v3(-1, 0, 1));
  }
  builder.rockSurface({ origin: v3(-half, 0, -half), u: v3(size, 0, 0), v: v3(0, 0, size), inward: UP, depth: 0, color: colors.floor, cell: 2 });
  // Teto: relevo para cima, formando uma abóbada irregular.
  builder.rockSurface({ origin: v3(-half, height, -half), u: v3(size, 0, 0), v: v3(0, 0, size), inward: v3(0, -1, 0), depth: 2.2, color: colors.ceiling, cell: 2.2 });
}

function stalactites(builder, count, spread, height) {
  for (let i = 0; i < count; i++) {
    const length = 0.8 + builder.random() * 2;
    builder.add(new THREE.ConeGeometry(0.3 + builder.random() * 0.4, length, 5), {
      position: [(builder.random() - 0.5) * spread, height + 0.6 - length / 2, (builder.random() - 0.5) * spread],
      rotation: [Math.PI, 0, 0],
      color: colors.wallDark,
      lumpy: 0.3,
    });
  }
}

function torch(builder, x, z, facing) {
  builder.add(new THREE.CylinderGeometry(0.08, 0.14, 0.9, 6), { position: [x, 2.7, z], color: colors.metal, material: 'metal' });
  builder.add(new THREE.TorusGeometry(0.26, 0.05, 4, 8), { position: [x, 3.15, z], rotation: [Math.PI / 2, 0, facing], color: colors.metal, material: 'metal' });
  for (const y of [2.42, 2.95]) builder.add(new THREE.CylinderGeometry(0.15, 0.15, 0.07, 8), { position: [x, y, z], color: 0x8a6a3a, material: 'metal' });
  builder.crystalCluster(x, 3.05, z, 0.6, 'crystal_amber');
  builder.add(new THREE.ConeGeometry(0.13, 0.55, 5), { position: [x, 3.45, z], color: 0xffc060, material: 'crystal_amber', lumpy: 0.3 });
}

/** Riscos luminosos em círculo no chão. */
function runeCircle(builder, radius, y, count) {
  for (let i = 0; i < count; i++) {
    const a = (i / count) * Math.PI * 2;
    const long = i % 3 === 0;
    builder.add(new THREE.BoxGeometry(long ? 0.5 : 0.24, 0.015, 0.07), {
      position: [Math.cos(a) * radius, y, Math.sin(a) * radius],
      rotation: [0, -a + (long ? 0 : Math.PI / 2), 0],
      color: colors.crystalPurple,
      material: 'crystal_purple',
    });
  }
}

/** A gruta central: 30 x 30 m, ~12 m de altura, monólito no centro. */
export function buildCave(seed) {
  const builder = new MeshBuilder(seed);
  const size = 30, height = 12;
  roomShell(builder, { size, height, chamfer: 6, wallColor: colors.wall, depth: 1.6 });
  stalactites(builder, 45, 24, height);

  // Estrado de pedra e monólito: a identidade visual da gruta.
  builder.add(new THREE.CylinderGeometry(3.6, 4, 0.25, 11), { position: [0, 0.125, 0], color: colors.stone });
  builder.add(new THREE.CylinderGeometry(0.45, 1.1, 5.2, 5), { position: [0, 2.8, 0], rotation: [0.05, 0.4, -0.09], color: colors.purpleRock, lumpy: 0.25 });
  builder.crystalCluster(0, 5.2, 0, 1.3, 'crystal_purple');
  for (let i = 0; i < 7; i++) {
    const angle = (i / 7) * Math.PI * 2;
    builder.boulder(Math.cos(angle) * 3, 0.35, Math.sin(angle) * 3, 0.35 + builder.random() * 0.2);
    if (i % 2 === 0) builder.crystalCluster(Math.cos(angle) * 2.2, 0.2, Math.sin(angle) * 2.2, 0.8, 'crystal_green');
  }

  runeCircle(builder, 3.35, 0.257, 27);
  for (let i = 0; i < 40; i++) {
    const a = builder.random() * Math.PI * 2, d = 4.4 + builder.random() * 6;
    builder.boulder(Math.cos(a) * d, 0.02, Math.sin(a) * d, 0.05 + builder.random() * 0.09);
  }

  // Duas tochas ladeando cada passagem.
  for (let quarter = 0; quarter < 4; quarter++) {
    for (const x of [-3.8, 3.8]) {
      const p = v3(x, 0, -14.55).applyAxisAngle(UP, -quarter * Math.PI / 2);
      torch(builder, p.x, p.z, quarter * Math.PI / 2);
    }
  }

  // Entulho e cristais nos cantos.
  for (const sx of [-1, 1]) {
    for (const sz of [-1, 1]) {
      for (let i = 0; i < 5; i++) {
        builder.boulder(sx * (10.6 + builder.random()), 0.3, sz * (10.6 + builder.random()), 0.5 + builder.random() * 0.9);
      }
      builder.crystalCluster(sx * 10, 0, sz * 10, 1.4, sx === sz ? 'crystal_green' : 'crystal_purple');
    }
  }
  return builder.build('cave');
}

/** Arena de boss: 70 x 70 m, pilares e pedestal central. */
export function buildArena(seed) {
  const builder = new MeshBuilder(seed);
  const size = 70, height = 11;
  roomShell(builder, { size, height, chamfer: 12, wallColor: colors.wallDark, depth: 1.8 });
  stalactites(builder, 130, 60, height);

  for (const [x, z] of [[-18, -18], [18, -18], [-18, 18], [18, 18]]) {
    builder.add(new THREE.CylinderGeometry(1.6, 2.4, height + 1, 7), { position: [x, (height + 1) / 2, z], color: colors.stone, lumpy: 0.2 });
    builder.crystalCluster(x + 2.3, 0, z, 1.6, 'crystal_purple');
    builder.crystalCluster(x - 2.3, 0, z, 1.2, 'crystal_purple');
    builder.add(new THREE.CylinderGeometry(2.5, 2.85, 0.5, 7), { position: [x, 0.25, z], color: colors.stone, lumpy: 0.1 });
    builder.add(new THREE.CylinderGeometry(2.2, 1.85, 0.6, 7), { position: [x, height - 1.6, z], color: colors.stone, lumpy: 0.1 });
    builder.add(new THREE.TorusGeometry(2.4, 0.09, 4, 21), { position: [x, 2.3, z], rotation: [Math.PI / 2, 0, 0], color: colors.metal, material: 'metal' });
  }
  builder.add(new THREE.CylinderGeometry(5, 6, 0.1, 9), { position: [0, 0.05, 0], color: colors.purpleRock });
  runeCircle(builder, 5.4, 0.015, 36);
  return builder.build('boss_arena');
}

/** Moldura de passagem: pilares fora do vão de 5 m e viga acima de 5 m. */
export function buildPortal(seed) {
  const builder = new MeshBuilder(seed);
  for (const x of [-3, 3]) {
    for (let i = 0; i < 4; i++) {
      builder.block(1, 1.24, 1.3, 0.11, {
        position: [x, 0.65 + i * 1.28, 0],
        rotation: [0, (builder.random() - 0.5) * 0.25, 0],
        color: colors.stone,
        lumpy: 0.05,
      });
    }
    builder.block(1.3, 0.34, 1.6, 0.08, { position: [x, 0.17, 0], color: colors.stone });
    builder.block(1.25, 0.28, 1.55, 0.07, { position: [x, 4.92, 0], color: colors.stone });
  }
  builder.block(7.2, 1.15, 1.3, 0.14, { position: [0, 5.6, 0], color: colors.stone });
  builder.block(7.5, 0.22, 1.5, 0.06, { position: [0, 6.27, 0], color: colors.stone });
  // Pedra-chave com o cristal engastado, igual dos dois lados.
  builder.add(new THREE.CylinderGeometry(0.78, 0.55, 1.34, 6), { position: [0, 5.58, 0], color: 0x6a6478, lumpy: 0.05 });
  for (const side of [-1, 1]) {
    builder.add(new THREE.TorusGeometry(0.5, 0.06, 4, 8), { position: [0, 5.55, side * 0.7], color: colors.metal, material: 'metal' });
    for (const x of [-2.9, -1.8, 1.8, 2.9]) builder.add(new THREE.OctahedronGeometry(0.09), { position: [x, 5.6, side * 0.66], color: colors.metal, material: 'metal' });
  }
  builder.add(new THREE.OctahedronGeometry(0.45, 0), { position: [0, 5.55, 0], scale: [1, 1, 1.7], color: colors.crystalGreen, material: 'crystal_green' });
  return builder.build('portal');
}

/** Luminária de parede dos corredores. Origem na parede, frente para +Z. */
export function buildLamp(seed) {
  const builder = new MeshBuilder(seed);
  builder.add(new THREE.BoxGeometry(0.5, 0.12, 0.5), { position: [0, 0, 0.2], color: colors.metal, material: 'metal' });
  builder.crystalCluster(0, 0.06, 0.24, 0.55, 'crystal_green');
  // Espelho de ferro na parede, escora e garras segurando o cristal.
  builder.block(0.34, 0.46, 0.06, 0.02, { position: [0, -0.16, 0.03], color: colors.metal, material: 'metal' });
  builder.add(new THREE.BoxGeometry(0.07, 0.07, 0.44), { position: [0, -0.2, 0.19], rotation: [-0.75, 0, 0], color: colors.metal, material: 'metal' });
  for (const [x, z] of [[-0.22, 0.2], [0.22, 0.2], [0, 0.42]]) {
    builder.add(new THREE.ConeGeometry(0.045, 0.22, 4), { position: [x, 0.14, z], rotation: [(z - 0.22) * -1.2, 0, x * 1.4], color: colors.metal, material: 'metal' });
  }
  return builder.build('wall_lamp');
}
