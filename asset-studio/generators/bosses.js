// Os seis bosses que faltavam, o baú e dois projéteis. Peças rígidas, como o Carcereiro:
// corpo (origem no quadril), cabeça (origem no pescoço), braço (origem no ombro, pende para -Y)
// e perna (origem no quadril, pé em -Y). Proporções iguais às de BossBody em game/scripts/bosses.
import * as THREE from 'three';
import { MeshBuilder } from './lib/mesh-builder.js';

const smooth = (seed) => new MeshBuilder(seed, { smooth: true });
const ball = (b, position, scale, color, material = 'skin', lumpy = 0.06) =>
  b.add(new THREE.IcosahedronGeometry(1, 2), { position, scale, color, material, lumpy });
const tube = (b, position, rotation, top, bottom, length, color, material = 'skin', lumpy = 0) =>
  b.add(new THREE.CylinderGeometry(top, bottom, length, 14, 4), { position, rotation, color, material, lumpy });
const cone = (b, position, rotation, radius, length, color, material = 'skin', sides = 8) =>
  b.add(new THREE.ConeGeometry(radius, length, sides, 2), { position, rotation, color, material });
const ring = (b, position, radius, thickness, color, material = 'metal', rotation = [Math.PI / 2, 0, 0], scale = [1, 1, 1]) =>
  b.add(new THREE.TorusGeometry(radius, thickness, 8, 28), { position, rotation, color, material, scale });

/** Braço genérico: ombro, braço, cotovelo, antebraço e mão no fim (y = -length). */
function limb(b, length, top, bottom, color, handColor = color, handScale = 1) {
  ball(b, [0, 0, 0], [top * 1.15, top * 1.15, top * 1.15], color);
  tube(b, [0, -length * 0.25, 0], [0, 0, 0], top, top * 0.85, length * 0.5, color);
  ball(b, [0, -length * 0.5, 0], [top * 0.85, top * 0.85, top * 0.85], color);
  tube(b, [0, -length * 0.74, 0], [0, 0, 0], top * 0.85, bottom, length * 0.48, color);
  ball(b, [0, -length, -0.02], [bottom * 1.3 * handScale, bottom * 1.5 * handScale, bottom * 1.1 * handScale], handColor);
}

/** Perna: coxa, joelho, canela e pé (no chão em y = -hips). */
function leg(b, hips, top, color, footColor = color, foot = [0.2, 0.14, 0.34]) {
  tube(b, [0, -hips * 0.26, 0], [0, 0, 0], top, top * 0.8, hips * 0.52, color);
  ball(b, [0, -hips * 0.52, -0.02], [top * 0.85, top * 0.8, top * 0.85], color);
  tube(b, [0, -hips * 0.76, 0], [0, 0, 0], top * 0.78, top * 0.62, hips * 0.46, color);
  b.block(foot[0], foot[1], foot[2], 0.05, { position: [0, -hips + foot[1] / 2, -foot[2] * 0.25], color: footColor, material: 'skin' });
}

/** O Adiador: andarilho magro de sobretudo, cabeça de ampulheta, ponteiros nas mãos. */
function adiador() {
  const ROBE = 0x4a4f63, ROBE_DARK = 0x30333f, BRASS = 0xb89040, GLASS = 0xffd27a;
  const body = smooth(201);
  tube(body, [0, 0.55, 0], [0, 0, 0], 0.42, 0.32, 1.1, ROBE);
  b_coat(body, ROBE_DARK);
  ring(body, [0, 0.05, 0], 0.36, 0.05, BRASS);
  for (let i = 0; i < 5; i++) body.add(new THREE.CylinderGeometry(0.035, 0.035, 0.02, 12), { position: [0, 0.25 + i * 0.17, -0.37], rotation: [Math.PI / 2, 0, 0], color: BRASS, material: 'metal' });
  ring(body, [0, 1.08, 0], 0.3, 0.06, BRASS);
  // Relógio de bolso pendurado.
  body.add(new THREE.CylinderGeometry(0.13, 0.13, 0.04, 24), { position: [0.25, 0.4, -0.37], rotation: [Math.PI / 2, 0, 0], color: BRASS, material: 'metal' });
  body.add(new THREE.CylinderGeometry(0.11, 0.11, 0.05, 24), { position: [0.25, 0.4, -0.38], rotation: [Math.PI / 2, 0, 0], color: 0xf0e8d0, material: 'skin' });

  const head = smooth(203);
  tube(head, [0, 0.06, 0], [0, 0, 0], 0.09, 0.11, 0.14, ROBE_DARK);
  for (const y of [0.16, 0.88]) head.add(new THREE.CylinderGeometry(0.34, 0.34, 0.06, 28), { position: [0, y, 0], color: BRASS, material: 'metal' });
  head.add(new THREE.ConeGeometry(0.3, 0.34, 24, 2), { position: [0, 0.35, 0], rotation: [Math.PI, 0, 0], color: GLASS, material: 'crystal_amber' });
  head.add(new THREE.ConeGeometry(0.3, 0.34, 24, 2), { position: [0, 0.69, 0], color: GLASS, material: 'crystal_amber' });
  for (let i = 0; i < 4; i++) {
    const a = (i / 4) * Math.PI * 2 + Math.PI / 4;
    tube(head, [Math.cos(a) * 0.3, 0.52, Math.sin(a) * 0.3], [0, 0, 0], 0.025, 0.025, 0.72, BRASS, 'metal');
  }
  // Olhos de brasa no vidro.
  for (const side of [-1, 1]) ball(head, [side * 0.09, 0.6, -0.17], [0.04, 0.03, 0.02], 0xffe060, 'eye', 0);

  const arm = smooth(205);
  limb(arm, 1.5, 0.11, 0.08, ROBE, 0x9a8a7a);
  // Ponteiro de relógio como lâmina.
  arm.plate([[-0.05, 0], [-0.08, -0.25], [0, -0.85], [0.08, -0.25], [0.05, 0]], { thickness: 0.03, position: [0, -1.55, -0.05], color: BRASS });
  ring(arm, [0, -1.2, 0], 0.1, 0.025, BRASS);

  const legs = smooth(207);
  leg(legs, 1.35, 0.11, ROBE_DARK, 0x2a2420);
  return [body.build('adiador_body'), head.build('adiador_head'), arm.build('adiador_arm'), legs.build('adiador_leg')];
}

/** Barra do sobretudo: cone aberto abaixo do quadril. */
function b_coat(b, color) {
  b.add(new THREE.CylinderGeometry(0.4, 0.62, 1.0, 28, 4, true), { position: [0, -0.45, 0.02], color, material: 'skin' });
}

/** As Máscaras: bufão de losangos, gola franzida, máscara branca com chapéu de três pontas e guizos. */
function mascaras() {
  const PURPLE = 0x6a2c8a, TEAL = 0x2a8a84, GOLD = 0xd4a640, WHITE = 0xf2ece0;
  const body = smooth(211);
  ball(body, [0, 0.5, 0], [0.38, 0.55, 0.28], PURPLE);
  for (let i = 0; i < 6; i++) {
    const y = 0.15 + i * 0.13;
    body.add(new THREE.OctahedronGeometry(0.11, 0), { position: [((i % 2) - 0.5) * 0.2, y, -0.27], scale: [1, 1.3, 0.3], color: i % 2 ? TEAL : GOLD, material: 'skin' });
  }
  // Gola franzida.
  for (let i = 0; i < 16; i++) {
    const a = (i / 16) * Math.PI * 2;
    ball(body, [Math.cos(a) * 0.3, 1.0, Math.sin(a) * 0.24], [0.1, 0.06, 0.1], WHITE, 'skin', 0);
  }
  body.add(new THREE.CylinderGeometry(0.32, 0.5, 0.45, 20, 2, true), { position: [0, -0.15, 0], color: TEAL, material: 'skin' });
  for (let i = 0; i < 8; i++) {
    const a = (i / 8) * Math.PI * 2;
    cone(body, [Math.cos(a) * 0.48, -0.42, Math.sin(a) * 0.48], [Math.PI, 0, 0], 0.08, 0.18, i % 2 ? PURPLE : GOLD);
  }

  const head = smooth(213);
  tube(head, [0, 0.05, 0], [0, 0, 0], 0.07, 0.08, 0.12, WHITE);
  ball(head, [0, 0.3, 0], [0.24, 0.3, 0.22], WHITE);
  for (const side of [-1, 1]) {
    ball(head, [side * 0.09, 0.36, -0.19], [0.05, 0.035, 0.03], 0x120a18, 'skin', 0);
    ball(head, [side * 0.09, 0.36, -0.205], [0.018, 0.018, 0.01], 0xe0b0ff, 'crystal_purple', 0);
    cone(head, [side * 0.09, 0.27, -0.2], [0, 0, 0], 0.012, 0.09, 0x3a1a4a); // lágrima pintada
  }
  ring(head, [0, 0.19, -0.18], 0.08, 0.012, 0x7a1a2a, 'skin', [0.3, 0, 0], [1.4, 0.6, 1]); // sorriso
  // Chapéu de três pontas com guizos.
  for (const [rx, rz, color] of [[0, -0.9, PURPLE], [0, 0.9, TEAL], [0.9, 0, GOLD]]) {
    const dir = [Math.sin(rz) * 0.4, 0.55, Math.sin(rx) * 0.4];
    head.add(new THREE.ConeGeometry(0.12, 0.6, 12, 3), { position: [dir[0] * 0.9, dir[1], dir[2] * 0.9], rotation: [rx, 0, rz], color, material: 'skin', lumpy: 0.05 });
    head.add(new THREE.SphereGeometry(0.05, 12, 8), { position: [dir[0] * 2, 0.75, dir[2] * 2], color: GOLD, material: 'metal' });
  }
  // Máscaras menores em volta da cabeça, como uma coroa.
  for (let i = 0; i < 5; i++) {
    const a = (i / 5) * Math.PI * 2 + 0.3;
    ball(head, [Math.cos(a) * 0.34, 0.5, Math.sin(a) * 0.34], [0.08, 0.1, 0.03], i % 2 ? 0xd06080 : 0x80d0c0, 'skin', 0);
  }

  const arm = smooth(215);
  limb(arm, 1.1, 0.08, 0.06, PURPLE, WHITE);
  for (const y of [-0.3, -0.6, -0.85]) ring(arm, [0, y, 0], 0.085, 0.02, y > -0.5 ? TEAL : GOLD, 'skin');

  const legs = smooth(217);
  leg(legs, 1.2, 0.09, TEAL, PURPLE, [0.14, 0.1, 0.36]);
  for (const y of [-0.25, -0.5, -0.75, -1.0]) ring(legs, [0, y, 0], 0.09, 0.018, PURPLE, 'skin');
  cone(legs, [0, -1.12, -0.28], [-1.4, 0, 0], 0.05, 0.2, PURPLE); // bico da sapatilha

  const mask = smooth(219);
  ball(mask, [0, 0, 0], [0.32, 0.4, 0.08], WHITE, 'skin', 0);
  for (const side of [-1, 1]) ball(mask, [side * 0.12, 0.08, -0.06], [0.07, 0.05, 0.03], 0x120a18, 'skin', 0);
  ring(mask, [0, -0.14, -0.06], 0.1, 0.015, 0x7a1a2a, 'skin', [0, 0, 0], [1.3, 0.5, 1]);

  return [body.build('mascaras_body'), head.build('mascaras_head'), arm.build('mascaras_arm'), legs.build('mascaras_leg'), mask.build('mascaras_mask')];
}

/** O Devorador: barriga enorme com uma boca dentada; cabeça pequena e braços grossos. */
function devorador() {
  const FLESH = 0x8a9a52, FLESH_DARK = 0x5e6a36, LIP = 0x6a2a2a, TOOTH = 0xe8dcb0;
  const body = smooth(221);
  ball(body, [0, 0.85, 0], [1.25, 1.15, 1.1], FLESH, 'skin', 0.04);
  ball(body, [0, 1.55, 0.15], [0.95, 0.5, 0.8], FLESH_DARK, 'skin', 0.04);
  // A boca na barriga: lábios, interior escuro, dentes.
  ring(body, [0, 0.8, -1.02], 0.55, 0.13, LIP, 'skin', [0, 0, 0], [1.2, 0.75, 1]);
  ball(body, [0, 0.8, -0.98], [0.62, 0.38, 0.12], 0x1a0808, 'skin', 0);
  for (let i = 0; i < 9; i++) {
    const x = (i - 4) * 0.13;
    cone(body, [x, 1.06 - Math.abs(x) * 0.25, -1.05], [Math.PI, 0, 0], 0.045, 0.16, TOOTH, 'skin', 6);
    cone(body, [x, 0.54 + Math.abs(x) * 0.25, -1.05], [0, 0, 0], 0.045, 0.14, TOOTH, 'skin', 6);
  }
  ball(body, [0, 0.62, -1.0], [0.3, 0.1, 0.1], 0xc04a5a, 'skin', 0); // língua
  // Cinto estourando e pústulas.
  ring(body, [0, 0.15, 0], 1.12, 0.06, 0x4a3020, 'skin', [Math.PI / 2, 0, 0], [1, 0.95, 1]);
  for (const [x, y, z] of [[0.8, 1.3, -0.5], [-0.9, 1.0, -0.55], [0.6, 0.4, -0.85], [-0.4, 1.6, -0.6]]) ball(body, [x, y, z], [0.09, 0.08, 0.09], 0xb6f04a, 'skin', 0);

  const head = smooth(223);
  ball(head, [0, 0.25, -0.1], [0.36, 0.32, 0.36], FLESH);
  ball(head, [0, 0.18, -0.4], [0.14, 0.1, 0.1], FLESH_DARK); // focinho
  for (const side of [-1, 1]) {
    ball(head, [side * 0.05, 0.18, -0.49], [0.025, 0.03, 0.02], 0x201010, 'skin', 0);
    ball(head, [side * 0.15, 0.36, -0.36], [0.06, 0.06, 0.04], 0xfff06a, 'eye', 0);
    cone(head, [side * 0.28, 0.5, -0.05], [0, 0, side * -0.6], 0.07, 0.2, FLESH_DARK);
  }

  const arm = smooth(225);
  limb(arm, 1.3, 0.24, 0.2, FLESH, FLESH_DARK, 1.4);
  for (let i = -1; i <= 1; i++) cone(arm, [i * 0.1, -1.55, -0.1], [-2.6, 0, 0], 0.045, 0.18, TOOTH);

  const legs = smooth(227);
  leg(legs, 0.95, 0.3, FLESH_DARK, FLESH_DARK, [0.5, 0.18, 0.6]);
  return [body.build('devorador_body'), head.build('devorador_head'), arm.build('devorador_arm'), legs.build('devorador_leg')];
}

/** O Dorminhoco: urso-preguiça enorme de pijama, gorro com pompom e travesseiro nas costas. */
function dorminhoco() {
  const FUR = 0x8a86b0, FUR_DARK = 0x5e5a86, PAJAMA = 0x4a6aa0, STRIPE = 0xd8d0e8, CAP = 0x3a4a80;
  const body = smooth(231);
  ball(body, [0, 0.8, 0], [1.25, 1.05, 1.15], PAJAMA, 'skin', 0.04);
  for (const y of [0.3, 0.7, 1.1, 1.5]) ring(body, [0, y, 0], 1.15 - Math.abs(y - 0.85) * 0.35, 0.04, STRIPE, 'skin', [Math.PI / 2, 0, 0], [1, 0.92, 1]);
  ball(body, [0, 0.75, -0.75], [0.8, 0.8, 0.45], STRIPE, 'skin', 0.03); // barriga clara
  // Travesseiro amarrado nas costas e cobertor nos ombros.
  body.block(1.5, 0.9, 0.4, 0.2, { position: [0, 1.1, 1.05], rotation: [-0.2, 0, 0], color: 0xe8e0f0, material: 'skin', lumpy: 0.08 });
  body.add(new THREE.CylinderGeometry(0.9, 1.3, 0.9, 28, 3, true, Math.PI * 0.2, Math.PI * 1.6), { position: [0, 1.45, 0.1], rotation: [0, Math.PI, 0], color: 0x7a3a5a, material: 'skin', lumpy: 0.04 });

  const head = smooth(233);
  ball(head, [0, 0.3, 0], [0.55, 0.48, 0.5], FUR);
  ball(head, [0, 0.18, -0.42], [0.3, 0.2, 0.18], FUR_DARK); // focinho
  ball(head, [0, 0.27, -0.58], [0.09, 0.07, 0.06], 0x241c30, 'skin', 0); // nariz
  for (const side of [-1, 1]) {
    ring(head, [side * 0.2, 0.42, -0.42], 0.07, 0.018, 0x241c30, 'skin', [0, 0, 0], [1, 0.35, 1]); // olho fechado
    ball(head, [side * 0.2, 0.46, -0.4], [0.1, 0.04, 0.05], FUR_DARK, 'skin', 0); // pálpebra pesada
    ball(head, [side * 0.45, 0.55, 0], [0.14, 0.14, 0.08], FUR_DARK);
  }
  // Gorro caído com pompom.
  head.add(new THREE.ConeGeometry(0.5, 0.9, 24, 4), { position: [0.15, 0.85, 0.15], rotation: [0.4, 0, -0.7], color: CAP, material: 'skin', lumpy: 0.05 });
  ring(head, [0, 0.62, 0], 0.5, 0.08, STRIPE, 'skin', [Math.PI / 2, 0, 0]);
  ball(head, [0.62, 0.98, 0.45], [0.14, 0.14, 0.14], STRIPE, 'skin', 0.2);

  const arm = smooth(235);
  limb(arm, 1.2, 0.26, 0.22, PAJAMA, FUR, 1.3);
  for (let i = -1; i <= 1; i++) cone(arm, [i * 0.11, -1.42, -0.12], [-2.4, 0, 0], 0.04, 0.22, 0xe8e0d0);
  ring(arm, [0, -0.95, 0], 0.24, 0.04, STRIPE, 'skin');

  const legs = smooth(237);
  leg(legs, 0.9, 0.32, PAJAMA, FUR, [0.55, 0.2, 0.7]);
  return [body.build('dorminhoco_body'), head.build('dorminhoco_head'), arm.build('dorminhoco_arm'), legs.build('dorminhoco_leg')];
}

/** O Espelho: figura alta de placas prateadas, rosto de espelho oval e coroa de cristais. */
function espelho() {
  const SILVER = 0xc8ccd8, DARK = 0x3a3e4e, GLASS = 0xe8f0ff, VIOLET = 0xb080ff;
  const body = smooth(241);
  ball(body, [0, 0.55, 0], [0.42, 0.62, 0.3], DARK);
  // Placas da armadura com espelho no peito.
  body.block(0.62, 0.5, 0.1, 0.04, { position: [0, 0.85, -0.28], color: SILVER, material: 'metal' });
  ball(body, [0, 0.85, -0.34], [0.22, 0.2, 0.03], GLASS, 'metal', 0);
  ring(body, [0, 0.85, -0.35], 0.22, 0.025, VIOLET, 'crystal_purple', [0, 0, 0], [1, 0.92, 1]);
  for (const side of [-1, 1]) {
    body.add(new THREE.SphereGeometry(0.22, 18, 10, 0, Math.PI * 2, 0, Math.PI * 0.5), { position: [side * 0.55, 1.12, 0], rotation: [0, 0, side * -0.4], scale: [1.1, 0.8, 1], color: SILVER, material: 'metal' });
    cone(body, [side * 0.62, 1.35, 0], [0, 0, side * -0.3], 0.05, 0.3, VIOLET, 'crystal_purple', 6);
  }
  body.add(new THREE.CylinderGeometry(0.35, 0.55, 0.7, 24, 2, true), { position: [0, -0.2, 0], color: SILVER, material: 'metal' });
  ring(body, [0, 0.12, 0], 0.4, 0.04, VIOLET, 'crystal_purple');

  const head = smooth(243);
  tube(head, [0, 0.06, 0], [0, 0, 0], 0.08, 0.1, 0.14, DARK);
  ball(head, [0, 0.42, 0], [0.26, 0.36, 0.12], GLASS, 'metal', 0);
  ring(head, [0, 0.42, 0], 0.27, 0.035, SILVER, 'metal', [0, 0, 0], [1, 1.35, 1]);
  for (let i = 0; i < 7; i++) {
    const a = -0.9 + i * 0.3;
    cone(head, [Math.sin(a) * 0.28, 0.78 + Math.cos(a) * 0.08, 0], [0, 0, -a], 0.04, 0.22 + (i === 3 ? 0.15 : 0), VIOLET, 'crystal_purple', 6);
  }
  for (const side of [-1, 1]) ball(head, [side * 0.09, 0.45, -0.11], [0.04, 0.02, 0.01], 0xffffff, 'eye', 0);

  const arm = smooth(245);
  limb(arm, 1.3, 0.09, 0.07, SILVER, DARK);
  arm.plate([[-0.03, 0], [-0.07, -0.2], [0, -0.75], [0.07, -0.2], [0.03, 0]], { thickness: 0.02, position: [0, -0.7, 0.05], color: GLASS });

  const legs = smooth(247);
  leg(legs, 1.45, 0.11, SILVER, DARK, [0.16, 0.12, 0.36]);
  return [body.build('espelho_body'), head.build('espelho_head'), arm.build('espelho_arm'), legs.build('espelho_leg')];
}

/** O Colecionador: corcunda de casaca, saco de tesouros nas costas, cartola, monóculo e anéis. */
function colecionador() {
  const COAT = 0x2e4a36, COAT_DARK = 0x1e3024, GOLD = 0xe0b040, SACK = 0x8a6a40, SKIN = 0x9aa07a;
  const body = smooth(251);
  ball(body, [0, 0.55, 0], [0.55, 0.6, 0.45], COAT);
  body.add(new THREE.CylinderGeometry(0.5, 0.7, 0.9, 24, 3, true), { position: [0, -0.2, 0.05], color: COAT_DARK, material: 'skin' });
  for (let i = 0; i < 4; i++) body.add(new THREE.SphereGeometry(0.04, 12, 8), { position: [0, 0.25 + i * 0.18, -0.44], color: GOLD, material: 'metal' });
  // O saco nas costas, com moedas caindo pela boca.
  ball(body, [0, 1.15, 0.7], [0.75, 0.7, 0.65], SACK, 'skin', 0.12);
  ring(body, [0, 1.75, 0.75], 0.2, 0.05, 0x5a4020, 'skin');
  for (let i = 0; i < 7; i++) body.add(new THREE.CylinderGeometry(0.08, 0.08, 0.02, 16), { position: [-0.3 + i * 0.1, 1.82 + (i % 3) * 0.05, 0.7 + (i % 2) * 0.1], rotation: [0.5 * i, 0, 0.3 * i], color: GOLD, material: 'metal' });
  ring(body, [0, 1.15, 0.05], 0.55, 0.05, 0x5a4020, 'skin', [0.3, 0, 0]); // alça

  const head = smooth(253);
  tube(head, [0, 0.06, 0], [0.2, 0, 0], 0.1, 0.12, 0.16, SKIN);
  ball(head, [0, 0.3, -0.05], [0.28, 0.3, 0.28], SKIN);
  cone(head, [0, 0.27, -0.38], [-1.75, 0, 0], 0.07, 0.28, SKIN); // narigão
  ring(head, [0.1, 0.36, -0.25], 0.06, 0.012, GOLD); // monóculo
  ball(head, [0.1, 0.36, -0.25], [0.05, 0.05, 0.01], 0xc0f0ff, 'eye', 0);
  ball(head, [-0.1, 0.36, -0.24], [0.035, 0.035, 0.02], 0xffd040, 'eye', 0);
  ball(head, [0, 0.12, -0.24], [0.12, 0.04, 0.05], 0x3a2020, 'skin', 0); // sorriso torto
  // Cartola com faixa dourada.
  head.add(new THREE.CylinderGeometry(0.38, 0.38, 0.04, 28), { position: [0, 0.55, 0], color: COAT_DARK, material: 'skin' });
  head.add(new THREE.CylinderGeometry(0.22, 0.24, 0.5, 28, 2), { position: [0, 0.8, 0], color: COAT_DARK, material: 'skin' });
  ring(head, [0, 0.62, 0], 0.235, 0.03, GOLD);

  const arm = smooth(255);
  limb(arm, 1.5, 0.11, 0.09, COAT, SKIN);
  ring(arm, [0, -1.15, 0], 0.11, 0.03, GOLD);
  for (let i = -1.5; i <= 1.5; i++) {
    tube(arm, [i * 0.045, -1.68, -0.06], [-0.6, 0, 0], 0.018, 0.012, 0.22, SKIN);
    ring(arm, [i * 0.045, -1.64, -0.04], 0.022, 0.008, GOLD, 'metal', [0.9, 0, 0]);
  }

  const legs = smooth(257);
  leg(legs, 1.1, 0.13, COAT_DARK, 0x2a1c14, [0.22, 0.12, 0.42]);

  const coin = smooth(259);
  coin.add(new THREE.CylinderGeometry(0.3, 0.3, 0.06, 28), { rotation: [Math.PI / 2, 0, 0], color: GOLD, material: 'metal' });
  ring(coin, [0, 0, -0.035], 0.22, 0.02, 0xf0d070, 'metal', [0, 0, 0]);
  return [body.build('colecionador_body'), head.build('colecionador_head'), arm.build('colecionador_arm'), legs.build('colecionador_leg'), coin.build('colecionador_coin')];
}

/** Baú de madeira com cintas de ferro. A tampa tem origem na dobradiça (atrás, em cima). Frente = -Z. */
function chest() {
  const WOOD = 0x6a4428, WOOD_DARK = 0x4a2e1a, IRON = 0x4a4a52, GOLD = 0xd0a040;
  const base = smooth(261);
  base.block(1.1, 0.6, 0.66, 0.04, { position: [0, 0.32, 0], color: WOOD, material: 'skin' });
  for (const x of [-0.42, 0, 0.42]) base.block(0.08, 0.62, 0.7, 0.01, { position: [x, 0.32, 0], color: IRON, material: 'metal' });
  base.block(0.14, 0.16, 0.05, 0.02, { position: [0, 0.54, -0.35], color: GOLD, material: 'metal' }); // fechadura
  for (const x of [-0.5, 0.5]) for (const z of [-0.29, 0.29]) base.add(new THREE.SphereGeometry(0.045, 10, 8), { position: [x, 0.05, z], color: IRON, material: 'metal' });

  const lid = smooth(263);
  // Meio cilindro deitado; a dobradiça (origem) fica na borda de trás.
  lid.add(new THREE.CylinderGeometry(0.33, 0.33, 1.1, 24, 1, false, 0, Math.PI), { position: [0, 0, -0.33], rotation: [0, 0, Math.PI / 2], color: WOOD_DARK, material: 'skin' });
  for (const x of [-0.42, 0.42]) lid.add(new THREE.CylinderGeometry(0.345, 0.345, 0.08, 24, 1, true, 0, Math.PI), { position: [x, 0, -0.33], rotation: [0, 0, Math.PI / 2], color: IRON, material: 'metal' });
  return [base.build('chest'), lid.build('chest_lid')];
}

export function buildBosses() {
  return [...adiador(), ...mascaras(), ...devorador(), ...dorminhoco(), ...espelho(), ...colecionador(), ...chest()];
}
