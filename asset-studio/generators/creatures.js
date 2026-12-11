// Personagens em peças rígidas: a origem de cada peça é a articulação, e o Godot as anima por código.
// Frente = -Z.
import * as THREE from 'three';
import { MeshBuilder } from './lib/mesh-builder.js';
import { colors } from '../materials/palette.js';

const SKIN = 0x7fae3c, SKIN_DARK = 0x4d6b2a, CLOTH = 0x8a2f55, TOOTH = 0xd9d2a8, PINK = 0xc0607a;

const ball = (b, position, scale, color, material = 'skin', lumpy = 0.22) =>
  b.add(new THREE.IcosahedronGeometry(1, 1), { position, scale, color, material, lumpy });
const limb = (b, position, rotation, top, bottom, length, color) =>
  b.add(new THREE.CylinderGeometry(top, bottom, length, 10, 4), { position, rotation, color, material: 'skin', lumpy: 0.06 });
const spike = (b, position, rotation, radius, length, color, material = 'skin') =>
  b.add(new THREE.ConeGeometry(radius, length, 6), { position, rotation, color, material });

const HAND = 0x9a7664, WRAP = 0x3d2a22, TRIM = 0xc9904a;

/** Antebraço, punho da manga e mão fechada no cabo (que corre no eixo Y). */
export function playerArm(b) {
  limb(b, [0.02, -0.06, 0.24], [1.3, 0, 0], 0.045, 0.07, 0.42, 0x8d6a58);
  limb(b, [0.01, -0.025, 0.12], [1.3, 0, 0], 0.056, 0.056, 0.09, CLOTH);
  for (const side of [-1, 1]) {
    b.add(new THREE.TorusGeometry(0.058, 0.007, 4, 10), { position: [0.01, -0.025 + side * 0.012, 0.12 + side * 0.043], rotation: [1.3 - Math.PI / 2, 0, 0], color: TRIM, material: 'skin' });
  }
  ball(b, [0.018, -0.006, 0.022], [0.058, 0.072, 0.055], HAND, 'skin', 0.12);
  // Quatro dedos, cada um em três falanges ao redor do cabo.
  for (let i = 0; i < 4; i++) {
    const y = 0.046 - i * 0.031;
    for (const [angle, r, size] of [[-1.45, 0.047, 0.021], [-2.35, 0.045, 0.019], [3.05, 0.043, 0.015]]) {
      ball(b, [Math.sin(angle) * r, y, Math.cos(angle) * r], [size, 0.0145, size], i % 2 ? 0x93705f : HAND, 'skin', 0.08);
    }
  }
  ball(b, [0.05, 0.045, -0.005], [0.022, 0.026, 0.034], HAND, 'skin', 0.08);
  ball(b, [0.032, 0.06, -0.038], [0.019, 0.018, 0.024], 0x93705f, 'skin', 0.08);
}

/** Voltas de couro no cabo. */
export function wraps(b, from, count, step, radius, color = WRAP) {
  for (let i = 0; i < count; i++) {
    b.add(new THREE.TorusGeometry(radius, 0.0065, 4, 8), { position: [0, from + i * step, 0], rotation: [Math.PI / 2 + (i % 2 ? 0.12 : -0.12), 0, 0], color, material: 'skin' });
  }
}

/** Rastejante: o inimigo ralé. Corcunda, cabeçudo, braços longos. */
export function buildRastejante() {
  const body = new MeshBuilder(41, { smooth: true }); // origem no quadril
  ball(body, [0, 0.28, 0.03], [0.27, 0.36, 0.24], SKIN);
  ball(body, [0, 0.46, 0.16], [0.24, 0.22, 0.22], SKIN_DARK);
  ball(body, [0, 0.0, 0], [0.24, 0.17, 0.2], CLOTH);
  for (let i = 0; i < 4; i++) spike(body, [0, 0.66 - i * 0.12, 0.3 + (i === 0 ? -0.02 : 0.04)], [1.1, 0, 0], 0.05, 0.2, TOOTH);

  const head = new MeshBuilder(43, { smooth: true }); // origem no pescoço
  ball(head, [0, 0.14, -0.06], [0.27, 0.21, 0.24], SKIN);
  ball(head, [0, 0.0, -0.14], [0.22, 0.09, 0.17], SKIN_DARK);
  ball(head, [-0.1, 0.19, -0.27], [0.075, 0.085, 0.05], 0xfff06a, 'eye', 0);
  ball(head, [0.12, 0.17, -0.27], [0.05, 0.055, 0.05], 0xfff06a, 'eye', 0);
  spike(head, [-0.32, 0.2, 0], [0, 0, 1.25], 0.07, 0.36, SKIN);
  spike(head, [0.32, 0.2, 0], [0, 0, -1.25], 0.07, 0.36, SKIN);
  for (let i = -2; i <= 2; i++) spike(head, [i * 0.065, 0.06, -0.29 + Math.abs(i) * 0.02], [Math.PI, 0, 0], 0.022, 0.07, TOOTH);

  const arm = new MeshBuilder(47, { smooth: true }); // origem no ombro; pende para baixo
  limb(arm, [0, -0.2, 0], [0, 0, 0], 0.085, 0.055, 0.42, SKIN);
  limb(arm, [0, -0.55, -0.06], [0.3, 0, 0], 0.06, 0.09, 0.4, SKIN_DARK);
  ball(arm, [0, -0.78, -0.13], [0.1, 0.09, 0.11], SKIN);
  for (let i = -1; i <= 1; i++) spike(arm, [i * 0.055, -0.87, -0.2], [-2.5, 0, 0], 0.022, 0.17, TOOTH);

  const leg = new MeshBuilder(53, { smooth: true }); // origem na virilha
  limb(leg, [0, -0.18, -0.03], [0.35, 0, 0], 0.11, 0.07, 0.4, SKIN_DARK);
  limb(leg, [0, -0.46, 0.0], [-0.3, 0, 0], 0.065, 0.05, 0.32, SKIN);
  ball(leg, [0, -0.61, -0.09], [0.09, 0.05, 0.17], PINK);

  // Detalhes: sobrancelha, pupilas, narinas, verrugas, corda na cintura, tanga e garras dos pés.
  ball(head, [-0.105, 0.275, -0.25], [0.11, 0.032, 0.06], SKIN_DARK, 'skin', 0.15);
  ball(head, [0.12, 0.245, -0.25], [0.09, 0.028, 0.055], SKIN_DARK, 'skin', 0.15);
  ball(head, [-0.095, 0.185, -0.318], [0.016, 0.042, 0.01], 0x241408, 'skin', 0);
  ball(head, [0.115, 0.17, -0.318], [0.012, 0.03, 0.01], 0x241408, 'skin', 0);
  for (const side of [-1, 1]) {
    ball(head, [side * 0.035, 0.09, -0.3], [0.014, 0.012, 0.012], 0x241408, 'skin', 0);
    spike(head, [side * 0.31, 0.2, -0.025], [0, 0, side * -1.25], 0.035, 0.25, PINK);
  }
  for (const [x, y, z] of [[0.19, 0.42, 0.12], [-0.2, 0.34, 0.1], [-0.12, 0.55, 0.22], [0.1, 0.2, 0.22]]) ball(body, [x, y, z], [0.04, 0.035, 0.04], SKIN_DARK);
  body.add(new THREE.TorusGeometry(0.215, 0.022, 4, 12), { position: [0, 0.1, 0.01], rotation: [Math.PI / 2, 0, 0], scale: [1.08, 0.9, 1], color: 0x8a6a3a, material: 'skin' });
  body.block(0.17, 0.25, 0.03, 0.012, { position: [0, -0.09, -0.2], rotation: [0.12, 0, 0], color: 0x6e2442, material: 'skin', lumpy: 0.08 });
  for (let i = -1; i <= 1; i++) spike(leg, [i * 0.055, -0.62, -0.25], [-1.57, 0, 0], 0.02, 0.09, TOOTH);

  return [body.build('rastejante_body'), head.build('rastejante_head'), arm.build('rastejante_arm'), leg.build('rastejante_leg')];
}

/** Arma do jogador vista em primeira pessoa: braço, mão e cutelo de pedra. Origem no punho. */
export function buildWeapon() {
  const b = new MeshBuilder(61, { smooth: true });
  // A mão agora é a do herói (terceira pessoa): a arma vem sozinha.
  limb(b, [0, 0.14, 0], [0, 0, 0], 0.025, 0.031, 0.5, 0x6b4a2c);
  wraps(b, -0.095, 3, 0.017, 0.032);
  wraps(b, 0.085, 6, 0.019, 0.029);
  b.add(new THREE.OctahedronGeometry(0.045), { position: [0, -0.13, 0], scale: [1, 0.8, 1], color: colors.metal, material: 'metal' });
  for (const y of [0.285, 0.375]) b.add(new THREE.CylinderGeometry(0.036, 0.036, 0.022, 8), { position: [0, y, 0], color: colors.metal, material: 'metal' });

  // Lâmina larga, com o fio mais claro e duas lascas.
  b.plate([[0.035, 0.29], [-0.05, 0.28], [-0.1, 0.235], [-0.17, 0.215], [-0.205, 0.3], [-0.215, 0.43], [-0.19, 0.555], [-0.11, 0.63], [-0.04, 0.575], [0.035, 0.555]],
    { thickness: 0.024, bevel: 0.008, color: 0x8b92a1 });
  b.plate([[-0.17, 0.215], [-0.235, 0.3], [-0.255, 0.38], [-0.218, 0.4], [-0.25, 0.43], [-0.235, 0.51], [-0.205, 0.525], [-0.215, 0.56], [-0.11, 0.63], [-0.19, 0.545], [-0.212, 0.43], [-0.2, 0.31]],
    { thickness: 0.006, bevel: 0.004, color: 0xdfe5ee });
  // Reforço no olho da lâmina, rebites e contrapeso.
  b.block(0.056, 0.2, 0.075, 0.012, { position: [0, 0.41, 0.005], color: 0x6f6458, material: 'metal' });
  for (const side of [-1, 1]) {
    for (const y of [0.345, 0.41, 0.475]) b.add(new THREE.OctahedronGeometry(0.014), { position: [side * 0.03, y, 0.005], color: 0xd9b36a, material: 'metal' });
  }
  spike(b, [0, 0.41, 0.085], [Math.PI / 2, 0, 0], 0.028, 0.11, 0xc9ced8, 'metal');
  spike(b, [0, 0.66, 0], [0, 0, 0], 0.026, 0.12, 0xc9ced8, 'metal');
  // fim da lâmina
  return b.build('weapon');
}
