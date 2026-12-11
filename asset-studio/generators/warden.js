// O Carcereiro (peças rígidas, como em creatures.js) e a Espada do Discernimento. Frente = -Z.
import * as THREE from 'three';
import { MeshBuilder } from './lib/mesh-builder.js';
import { playerArm, wraps } from './creatures.js';

const HIDE = 0x9a3b34, HIDE_DARK = 0x5e2428, IRON = 0x5d626e, RUST = 0x7a4a30, LEATHER = 0x3d2a22, TOOTH = 0xd9d2a8, CLOTH = 0x8a2f55;

const ball = (b, position, scale, color, material = 'skin', lumpy = 0.2) =>
  b.add(new THREE.IcosahedronGeometry(1, 1), { position, scale, color, material, lumpy });
const limb = (b, position, rotation, top, bottom, length, color) =>
  b.add(new THREE.CylinderGeometry(top, bottom, length, 10, 4), { position, rotation, color, material: 'skin', lumpy: 0.06 });
const spike = (b, position, rotation, radius, length, color, material = 'skin') =>
  b.add(new THREE.ConeGeometry(radius, length, 6), { position, rotation, color, material });

/** Brutamontes de uns 3,4 m com a cabeça numa gaiola de ferro. */
export function buildWarden() {
  const body = new MeshBuilder(91, { smooth: true }); // origem no quadril
  ball(body, [0, 0.75, 0], [0.85, 0.8, 0.55], HIDE);
  ball(body, [0, 0.22, -0.05], [0.62, 0.45, 0.45], HIDE_DARK);
  ball(body, [0, 1.12, 0.22], [0.9, 0.5, 0.45], HIDE_DARK);
  body.add(new THREE.CylinderGeometry(0.62, 0.68, 0.3, 8), { position: [0, 0.05, 0], color: LEATHER, material: 'skin' });
  body.add(new THREE.BoxGeometry(0.5, 0.8, 0.12), { position: [0, -0.35, -0.5], color: LEATHER, material: 'skin' });
  for (const side of [-1, 1]) {
    ball(body, [side * 0.8, 1.15, 0], [0.4, 0.36, 0.4], HIDE);
    for (let i = 0; i < 3; i++) spike(body, [side * (0.7 + i * 0.17), 1.48 - i * 0.09, 0.05], [0, 0, side * -0.5], 0.09, 0.42, IRON, 'metal');
  }
  for (const y of [0.55, 0.85]) body.add(new THREE.TorusGeometry(0.8, 0.055, 4, 14), { position: [0, y, 0], rotation: [Math.PI / 2, 0, 0], scale: [1, 0.68, 1], color: IRON, material: 'metal' });

  const face = (b) => {
    ball(b, [0, 0.12, -0.05], [0.34, 0.36, 0.32], HIDE);
    ball(b, [0, -0.12, -0.2], [0.3, 0.14, 0.2], HIDE_DARK);
    for (const side of [-1, 1]) {
      ball(b, [side * 0.13, 0.17, -0.35], [0.075, 0.055, 0.05], 0xfff06a, 'eye', 0);
      spike(b, [side * 0.17, -0.02, -0.38], [0, 0, side * 0.25], 0.05, 0.2, TOOTH);
    }
  };

  const head = new MeshBuilder(93, { smooth: true }); // origem no pescoço
  face(head);
  for (let i = 0; i < 8; i++) {
    const a = (i / 8) * Math.PI * 2 + Math.PI / 8;
    head.add(new THREE.CylinderGeometry(0.035, 0.035, 0.95, 5), { position: [Math.sin(a) * 0.5, 0.12, Math.cos(a) * 0.5 - 0.05], color: IRON, material: 'metal' });
  }
  for (const y of [-0.34, 0.58]) head.add(new THREE.TorusGeometry(0.5, 0.06, 4, 12), { position: [0, y, -0.05], rotation: [Math.PI / 2, 0, 0], color: RUST, material: 'metal' });
  head.add(new THREE.ConeGeometry(0.5, 0.35, 8), { position: [0, 0.76, -0.05], color: RUST, material: 'metal' });

  const free = new MeshBuilder(93, { smooth: true }); // segunda fase: gaiola quebrada
  face(free);
  for (const side of [-1, 1]) spike(free, [side * 0.27, 0.46, -0.05], [0, 0, side * -0.55], 0.11, 0.55, TOOTH);
  free.add(new THREE.TorusGeometry(0.42, 0.06, 4, 10, Math.PI * 1.2), { position: [0, -0.3, -0.02], rotation: [Math.PI / 2, 0, 0.4], color: RUST, material: 'metal' });

  const arm = new MeshBuilder(95, { smooth: true }); // origem no ombro
  limb(arm, [0, -0.4, 0], [0, 0, 0], 0.27, 0.2, 0.85, HIDE);
  limb(arm, [0, -1.15, -0.06], [0.1, 0, 0], 0.22, 0.31, 0.8, HIDE_DARK);
  arm.add(new THREE.CylinderGeometry(0.34, 0.34, 0.26, 8), { position: [0, -1.4, -0.09], color: IRON, material: 'metal' });
  ball(arm, [0, -1.68, -0.1], [0.3, 0.28, 0.3], HIDE);

  const leg = new MeshBuilder(97, { smooth: true }); // origem na virilha
  limb(leg, [0, -0.38, 0], [0.1, 0, 0], 0.32, 0.24, 0.75, HIDE_DARK);
  limb(leg, [0, -0.95, 0.03], [-0.1, 0, 0], 0.24, 0.2, 0.6, HIDE);
  leg.add(new THREE.BoxGeometry(0.5, 0.24, 0.7), { position: [0, -1.23, -0.12], color: LEATHER, material: 'skin', lumpy: 0.1 });

  const bomb = new MeshBuilder(99, { smooth: true }); // bola da corrente, origem no centro
  bomb.add(new THREE.IcosahedronGeometry(0.46, 1), { color: IRON, material: 'metal', lumpy: 0.1 });
  for (const [x, y, z] of [[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]]) {
    const turn = new THREE.Euler().setFromQuaternion(new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), new THREE.Vector3(x, y, z)));
    spike(bomb, [x * 0.55, y * 0.55, z * 0.55], [turn.x, turn.y, turn.z], 0.11, 0.34, 0xc9ced8, 'metal');
  }

  // Detalhes de carcereiro: rebites, correia, molho de chaves, cadeado, unhas e elos rompidos.
  const rivet = (b, position, size = 0.045, color = 0xb8a074) => b.add(new THREE.OctahedronGeometry(size), { position, color, material: 'metal' });
  const link = (b, position, turn) => b.add(new THREE.TorusGeometry(0.08, 0.024, 4, 8), { position, rotation: [0, turn, 0], scale: [1, 1.35, 1], color: IRON, material: 'metal' });

  for (const y of [0.55, 0.85]) {
    for (let i = 0; i < 9; i++) {
      const a = -Math.PI * 0.5 + (i - 4) * 0.3;
      rivet(body, [Math.cos(a) * 0.86, y, Math.sin(a) * 0.59]);
    }
  }
  body.block(0.2, 1.35, 0.07, 0.03, { position: [0, 0.78, -0.57], rotation: [0.03, 0, 0.62], color: LEATHER, material: 'skin' });
  body.block(0.26, 0.2, 0.08, 0.03, { position: [0, 0.05, -0.66], color: RUST, material: 'metal' });
  body.add(new THREE.TorusGeometry(0.14, 0.022, 4, 10), { position: [0.42, -0.09, -0.58], color: 0xc9a24a, material: 'metal' });
  for (let i = -1; i <= 1; i++) {
    const x = 0.42 + i * 0.09, tilt = i * 0.28;
    body.add(new THREE.CylinderGeometry(0.018, 0.018, 0.3, 5), { position: [x + i * 0.03, -0.35, -0.6], rotation: [0, 0, tilt], color: 0xc9a24a, material: 'metal' });
    body.block(0.09, 0.07, 0.025, 0.008, { position: [x + i * 0.08, -0.48, -0.6], rotation: [0, 0, tilt], color: 0xc9a24a, material: 'metal' });
  }
  for (const [x, y, r] of [[-0.35, 1.0, 0.7], [-0.24, 1.08, 0.7]]) body.block(0.28, 0.025, 0.02, 0.008, { position: [x, y, -0.52], rotation: [0, 0, r], color: 0xd98a7a, material: 'skin' });

  for (const b of [head, free]) {
    ball(b, [-0.14, 0.27, -0.33], [0.15, 0.055, 0.09], HIDE_DARK, 'skin', 0.12);
    ball(b, [0.14, 0.27, -0.33], [0.15, 0.055, 0.09], HIDE_DARK, 'skin', 0.12);
    ball(b, [0, 0.07, -0.37], [0.08, 0.075, 0.07], HIDE, 'skin', 0.12);
    for (let i = -2; i <= 2; i++) spike(b, [i * 0.055, -0.08, -0.395], [0, 0, 0], 0.022, 0.075, TOOTH);
  }
  for (let i = 0; i < 8; i++) {
    const a = (i / 8) * Math.PI * 2 + Math.PI / 8;
    for (const y of [-0.34, 0.58]) rivet(head, [Math.sin(a) * 0.55, y, Math.cos(a) * 0.55 - 0.05]);
  }
  head.block(0.2, 0.18, 0.09, 0.025, { position: [0, -0.45, -0.57], color: 0xc9a24a, material: 'metal' });
  head.add(new THREE.TorusGeometry(0.065, 0.02, 4, 8, Math.PI), { position: [0, -0.36, -0.57], color: IRON, material: 'metal' });
  head.block(0.03, 0.07, 0.02, 0.006, { position: [0, -0.45, -0.62], color: 0x151018, material: 'skin' });

  for (let i = 0; i < 6; i++) {
    const a = (i / 6) * Math.PI * 2;
    rivet(arm, [Math.sin(a) * 0.35, -1.4, Math.cos(a) * 0.35 - 0.09]);
  }
  for (let i = 0; i < 3; i++) link(arm, [-0.06 * i, -1.6 - i * 0.15, 0.24 + i * 0.03], i % 2 ? 1.57 : 0.2);
  for (let i = -1; i <= 1; i++) {
    ball(arm, [i * 0.16, -1.84, -0.32], [0.075, 0.1, 0.09], HIDE_DARK);
    spike(arm, [i * 0.16, -1.9, -0.42], [-2.2, 0, 0], 0.035, 0.12, TOOTH);
    spike(leg, [i * 0.15, -1.28, -0.52], [-1.57, 0, 0], 0.055, 0.16, TOOTH);
  }
  leg.block(0.34, 0.3, 0.12, 0.05, { position: [0, -0.72, -0.24], color: IRON, material: 'metal' });
  for (const x of [-0.11, 0.11]) rivet(leg, [x, -0.72, -0.31], 0.035);
  bomb.add(new THREE.TorusGeometry(0.47, 0.035, 4, 16), { rotation: [Math.PI / 4, 0, 0], color: RUST, material: 'metal' });

  return [body.build('warden_body'), head.build('warden_head'), free.build('warden_head_free'), arm.build('warden_arm'), leg.build('warden_leg'), bomb.build('warden_ball')];
}

/** A Espada do Discernimento, com o braço do jogador. Origem no punho. */
export function buildSword() {
  const b = new MeshBuilder(111, { smooth: true });
  // A mão agora é a do herói (terceira pessoa): a arma vem sozinha.
  const gold = 0xffc94a, steel = 0xeef4ff;
  limb(b, [0, 0, 0], [0, 0, 0], 0.022, 0.024, 0.22, 0x2b2350);
  wraps(b, -0.095, 3, 0.017, 0.027, gold);
  b.add(new THREE.OctahedronGeometry(0.045), { position: [0, -0.13, 0], color: gold, material: 'crystal_amber' });
  b.add(new THREE.TorusGeometry(0.034, 0.008, 4, 10), { position: [0, -0.11, 0], rotation: [Math.PI / 2, 0, 0], color: gold, material: 'metal' });

  // Guarda curvada para cima, com uma gema de cada lado.
  b.plate([[-0.17, 0.165], [-0.12, 0.115], [-0.045, 0.085], [0.045, 0.085], [0.12, 0.115], [0.17, 0.165], [0.11, 0.145], [0.04, 0.128], [-0.04, 0.128], [-0.11, 0.145]],
    { thickness: 0.036, bevel: 0.008, color: gold });
  for (const side of [-1, 1]) {
    b.add(new THREE.OctahedronGeometry(0.022), { position: [side * 0.028, 0.108, 0], scale: [0.7, 1, 1], color: 0xb080ff, material: 'crystal_purple' });
  }

  // Lâmina chanfrada com veio de luz e três marcas.
  b.plate([[-0.047, 0.125], [-0.055, 0.2], [-0.046, 0.7], [0, 0.89], [0.046, 0.7], [0.055, 0.2], [0.047, 0.125]],
    { thickness: 0.01, bevel: 0.008, color: steel });
  b.add(new THREE.BoxGeometry(0.031, 0.52, 0.016), { position: [0, 0.41, 0], color: 0xfff2b0, material: 'eye' });
  for (const y of [0.24, 0.43, 0.62]) {
    b.add(new THREE.OctahedronGeometry(0.02), { position: [0, y, 0], scale: [1.1, 1.3, 1], color: 0xfff2b0, material: 'eye' });
  }
  return b.build('weapon_sword');
}
