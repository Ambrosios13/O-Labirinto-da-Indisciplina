// O herói (visto em terceira pessoa) e o esqueleto das hordas.
// Peças rígidas: a origem de cada uma é a articulação; o Godot anima por código. Frente = -Z.
import * as THREE from 'three';
import { MeshBuilder } from './lib/mesh-builder.js';

const SKIN = 0x9a7664, TUNIC = 0x8a2f55, TRIM = 0xc9904a, LEATHER = 0x3d2a22, CLOAK = 0x3b4256,
  CLOAK_DARK = 0x2a2f40, PANTS = 0x2e2a36, STEEL = 0x8d94a3;

const ball = (b, position, scale, color, material = 'skin', lumpy = 0.1) =>
  b.add(new THREE.IcosahedronGeometry(1, 1), { position, scale, color, material, lumpy });
const tube = (b, position, rotation, top, bottom, length, color, material = 'skin') =>
  b.add(new THREE.CylinderGeometry(top, bottom, length, 7), { position, rotation, color, material });
const cone = (b, position, rotation, radius, length, color, material = 'skin') =>
  b.add(new THREE.ConeGeometry(radius, length, 5), { position, rotation, color, material });
const ring = (b, position, radius, tube_, color, material = 'skin', rotation = [Math.PI / 2, 0, 0], scale = [1, 1, 1]) =>
  b.add(new THREE.TorusGeometry(radius, tube_, 4, 12), { position, rotation, color, material, scale });

/** Andarilho de capuz e capa, ~1,8 m. */
export function buildHero() {
  const body = new MeshBuilder(141); // origem no quadril (y 0,95 no Godot)
  ball(body, [0, 0.33, 0], [0.24, 0.3, 0.16], TUNIC);
  ball(body, [0, 0.47, -0.01], [0.27, 0.17, 0.17], TUNIC);
  ball(body, [0, 0.06, 0], [0.21, 0.13, 0.15], PANTS);
  ring(body, [0, 0.08, 0], 0.215, 0.028, LEATHER, 'skin', [Math.PI / 2, 0, 0], [1, 0.75, 1]);
  body.block(0.07, 0.07, 0.03, 0.01, { position: [0, 0.08, -0.17], color: TRIM, material: 'metal' });
  body.block(0.18, 0.34, 0.025, 0.01, { position: [0, -0.12, -0.15], rotation: [0.08, 0, 0], color: TUNIC, material: 'skin' });
  body.block(0.2, 0.025, 0.03, 0.006, { position: [0, -0.28, -0.165], color: TRIM, material: 'skin' });
  // Correia diagonal e bolsa.
  body.block(0.05, 0.62, 0.02, 0.01, { position: [0.02, 0.32, -0.16], rotation: [0.05, 0, 0.6], color: LEATHER, material: 'skin' });
  body.block(0.12, 0.11, 0.07, 0.025, { position: [0.2, -0.02, -0.07], color: LEATHER, material: 'skin' });
  // Ombreira de aço só no ombro esquerdo.
  body.add(new THREE.SphereGeometry(0.13, 9, 5, 0, Math.PI * 2, 0, Math.PI * 0.55), { position: [-0.3, 0.55, 0], rotation: [0, 0, 0.35], scale: [1.1, 0.8, 1.05], color: STEEL, material: 'metal' });
  for (const z of [-0.08, 0.08]) body.add(new THREE.OctahedronGeometry(0.016), { position: [-0.38, 0.58, z], color: TRIM, material: 'metal' });
  // Capa: meio cone aberto atrás, com a barra mais escura.
  body.add(new THREE.CylinderGeometry(0.25, 0.4, 1.05, 12, 3, true, -Math.PI / 2 - 0.25, Math.PI + 0.5),
    { position: [0, 0.06, 0.04], color: CLOAK, material: 'skin' });
  body.add(new THREE.CylinderGeometry(0.405, 0.41, 0.06, 12, 1, true, -Math.PI / 2 - 0.25, Math.PI + 0.5),
    { position: [0, -0.46, 0.04], color: CLOAK_DARK, material: 'skin' });
  // Cachecol dourado.
  ring(body, [0, 0.6, 0], 0.13, 0.045, TRIM);

  const head = new MeshBuilder(143); // origem no pescoço (0,62 acima do quadril)
  tube(head, [0, 0.04, 0], [0, 0, 0], 0.055, 0.065, 0.1, SKIN);
  ball(head, [0, 0.17, -0.01], [0.11, 0.13, 0.12], SKIN);
  ball(head, [0, 0.1, -0.06], [0.08, 0.05, 0.07], SKIN);
  cone(head, [0, 0.16, -0.13], [-1.7, 0, 0], 0.022, 0.06, 0x8a6654);
  for (const side of [-1, 1]) {
    ball(head, [side * 0.042, 0.19, -0.105], [0.018, 0.012, 0.01], 0x1c1420, 'skin', 0);
    ball(head, [side * 0.045, 0.215, -0.1], [0.03, 0.008, 0.012], 0x4a3226, 'skin', 0);
  }
  // Capuz: casca aberta na frente e ponta caída para trás.
  head.add(new THREE.SphereGeometry(0.155, 12, 8, Math.PI * 0.18, Math.PI * 1.64, 0, Math.PI * 0.62),
    { position: [0, 0.17, 0.01], rotation: [0, Math.PI, 0], color: CLOAK, material: 'skin' });
  cone(head, [0, 0.2, 0.15], [1.25, 0, 0], 0.075, 0.2, CLOAK);
  ring(head, [0, 0.07, 0.01], 0.13, 0.03, CLOAK_DARK);

  const arm = new MeshBuilder(145); // origem no ombro; pende para baixo (mão em y -0,62)
  ball(arm, [0, -0.02, 0], [0.085, 0.085, 0.085], TUNIC);
  tube(arm, [0, -0.16, 0], [0, 0, 0], 0.065, 0.055, 0.28, TUNIC);
  ball(arm, [0, -0.31, 0], [0.055, 0.05, 0.055], TUNIC);
  tube(arm, [0, -0.45, 0], [0, 0, 0], 0.058, 0.048, 0.24, LEATHER);
  ring(arm, [0, -0.36, 0], 0.06, 0.012, TRIM, 'skin', [Math.PI / 2, 0, 0]);
  ring(arm, [0, -0.54, 0], 0.052, 0.01, TRIM, 'skin', [Math.PI / 2, 0, 0]);
  ball(arm, [0, -0.62, -0.01], [0.05, 0.06, 0.045], SKIN);

  const leg = new MeshBuilder(147); // origem na virilha (pé em y -0,93)
  tube(leg, [0, -0.22, 0], [0, 0, 0], 0.085, 0.065, 0.44, PANTS);
  ball(leg, [0, -0.45, -0.01], [0.065, 0.06, 0.065], PANTS);
  tube(leg, [0, -0.66, 0], [0, 0, 0], 0.07, 0.06, 0.38, LEATHER);
  ring(leg, [0, -0.49, 0], 0.072, 0.018, LEATHER, 'skin', [Math.PI / 2, 0, 0]);
  leg.block(0.11, 0.08, 0.24, 0.03, { position: [0, -0.89, -0.05], color: LEATHER, material: 'skin' });

  return [body.build('hero_body'), head.build('hero_head'), arm.build('hero_arm'), leg.build('hero_leg')];
}

const BONE = 0xd8cfae, BONE_DARK = 0xa89c7c, RUST = 0x7a4a30, RAG = 0x5e2428;

/** Esqueleto de horda, ~1,75 m, espada enferrujada. */
export function buildSkeleton() {
  const body = new MeshBuilder(151); // origem no quadril (y 0,9)
  ball(body, [0, 0.02, 0], [0.16, 0.08, 0.1], BONE);
  for (let i = 0; i < 6; i++) body.add(new THREE.OctahedronGeometry(0.03), { position: [0, 0.1 + i * 0.075, 0.04], scale: [1.2, 0.8, 1], color: BONE_DARK, material: 'skin' });
  for (let i = 0; i < 4; i++) {
    const r = 0.16 - Math.abs(i - 1.3) * 0.02;
    body.add(new THREE.TorusGeometry(r, 0.014, 4, 12, Math.PI * 1.5), {
      position: [0, 0.27 + i * 0.07, -0.02], rotation: [Math.PI / 2 + 0.25, 0, Math.PI * 0.25 + Math.PI], scale: [1.1, 0.8, 1], color: BONE, material: 'skin',
    });
  }
  body.block(0.04, 0.24, 0.02, 0.008, { position: [0, 0.38, -0.15], color: BONE, material: 'skin' });
  tube(body, [0, 0.56, 0], [0, 0, Math.PI / 2], 0.02, 0.02, 0.44, BONE);
  body.block(0.26, 0.28, 0.02, 0.01, { position: [0.02, -0.14, -0.1], rotation: [0.1, 0, 0.08], color: RAG, material: 'skin', lumpy: 0.15 });
  ring(body, [0, 0.03, 0], 0.17, 0.018, RUST, 'metal', [Math.PI / 2, 0, 0], [1, 0.65, 1]);

  const head = new MeshBuilder(153); // origem no pescoço
  tube(head, [0, 0.04, 0], [0, 0, 0], 0.025, 0.03, 0.08, BONE_DARK);
  ball(head, [0, 0.17, 0.01], [0.115, 0.12, 0.13], BONE);
  head.block(0.15, 0.05, 0.1, 0.02, { position: [0, 0.07, -0.06], color: BONE, material: 'skin' });
  for (const side of [-1, 1]) {
    ball(head, [side * 0.045, 0.17, -0.1], [0.035, 0.035, 0.03], 0x120c14, 'skin', 0);
    ball(head, [side * 0.045, 0.17, -0.12], [0.012, 0.012, 0.008], 0x7dffd0, 'crystal_green', 0);
  }
  cone(head, [0, 0.12, -0.12], [Math.PI, 0, 0], 0.016, 0.035, 0x120c14);
  for (let i = -2; i <= 2; i++) head.add(new THREE.BoxGeometry(0.018, 0.022, 0.012), { position: [i * 0.022, 0.095, -0.115], color: 0xf0e8cc, material: 'skin' });
  // Elmo enferrujado, rachado, com uma crista.
  head.add(new THREE.SphereGeometry(0.135, 10, 5, 0, Math.PI * 2, 0, Math.PI * 0.42), { position: [0, 0.19, 0.01], color: RUST, material: 'metal', lumpy: 0.05 });
  head.block(0.03, 0.08, 0.24, 0.01, { position: [0, 0.31, 0.02], color: RUST, material: 'metal' });

  const arm = new MeshBuilder(155); // origem no ombro (mão em y -0,6)
  ball(arm, [0, 0, 0], [0.04, 0.04, 0.04], BONE);
  tube(arm, [0, -0.15, 0], [0, 0, 0], 0.022, 0.018, 0.28, BONE);
  ball(arm, [0, -0.3, 0], [0.032, 0.03, 0.032], BONE_DARK);
  tube(arm, [0, -0.44, 0], [0, 0, 0], 0.017, 0.015, 0.26, BONE);
  ball(arm, [0, -0.58, -0.01], [0.035, 0.03, 0.03], BONE);
  for (let i = -1; i <= 1; i++) cone(arm, [i * 0.018, -0.63, -0.02], [-2.6, 0, 0], 0.008, 0.06, BONE);

  const leg = new MeshBuilder(157); // origem na virilha (pé em y -0,88)
  tube(leg, [0, -0.21, 0], [0, 0, 0], 0.028, 0.022, 0.42, BONE);
  ball(leg, [0, -0.43, 0], [0.038, 0.036, 0.038], BONE_DARK);
  tube(leg, [0, -0.64, 0], [0, 0, 0], 0.022, 0.018, 0.4, BONE);
  leg.block(0.07, 0.04, 0.17, 0.015, { position: [0, -0.86, -0.04], color: BONE, material: 'skin' });

  const sword = new MeshBuilder(159); // origem no punho, lâmina em +Y
  tube(sword, [0, 0.0, 0], [0, 0, 0], 0.016, 0.018, 0.16, LEATHER);
  sword.add(new THREE.OctahedronGeometry(0.03), { position: [0, -0.1, 0], color: RUST, material: 'metal' });
  sword.block(0.04, 0.03, 0.2, 0.01, { position: [0, 0.095, 0], color: RUST, material: 'metal' });
  sword.plate([[-0.03, 0.1], [-0.034, 0.3], [-0.025, 0.36], [-0.035, 0.42], [-0.03, 0.66], [0, 0.76], [0.03, 0.66], [0.032, 0.5], [0.022, 0.46], [0.033, 0.4], [0.03, 0.1]],
    { thickness: 0.008, bevel: 0.006, color: 0x8a7f72 });

  return [body.build('skeleton_body'), head.build('skeleton_head'), arm.build('skeleton_arm'), leg.build('skeleton_leg'), sword.build('skeleton_sword')];
}
