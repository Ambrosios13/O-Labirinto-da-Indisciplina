// O goblin companheiro. Pele azul-esverdeada, capuz, cachecol e lanterna, para nunca ser
// confundido com o Rastejante. Peças rígidas; a origem de cada uma é a articulação. Frente = -Z.
import * as THREE from 'three';
import { MeshBuilder } from './lib/mesh-builder.js';

const SKIN = 0x62bda6, SKIN_DARK = 0x3f8d7e, HOOD = 0xb0602f, SCARF = 0xe8b83e, TUNIC = 0x55467a,
  LEATHER = 0x5a3b26, TOOTH = 0xefe8c8, INNER = 0xd9808c, PUPIL = 0x1c1420;

const ball = (b, position, scale, color, material = 'skin', lumpy = 0.12) =>
  b.add(new THREE.IcosahedronGeometry(1, 1), { position, scale, color, material, lumpy });
const tube = (b, position, rotation, top, bottom, length, color, material = 'skin') =>
  b.add(new THREE.CylinderGeometry(top, bottom, length, 10, 3), { position, rotation, color, material });
const cone = (b, position, rotation, radius, length, color, material = 'skin', scale = [1, 1, 1]) =>
  b.add(new THREE.ConeGeometry(radius, length, 5), { position, rotation, color, material, scale });

export function buildCompanion() {
  const body = new MeshBuilder(121, { smooth: true }); // origem no quadril
  tube(body, [0, 0.17, 0], [0, 0, 0], 0.11, 0.17, 0.34, TUNIC);
  ball(body, [0, 0.02, 0], [0.15, 0.09, 0.13], TUNIC);
  body.add(new THREE.TorusGeometry(0.155, 0.022, 4, 12), { position: [0, 0.09, 0], rotation: [Math.PI / 2, 0, 0], color: LEATHER, material: 'skin' });
  body.block(0.06, 0.05, 0.025, 0.008, { position: [0, 0.09, -0.17], color: SCARF, material: 'metal' });
  body.add(new THREE.TorusGeometry(0.11, 0.042, 5, 12), { position: [0, 0.35, 0], rotation: [Math.PI / 2, 0, 0], color: SCARF, material: 'skin' });
  body.block(0.07, 0.24, 0.025, 0.01, { position: [0.08, 0.23, -0.15], rotation: [0.18, 0, 0.2], color: SCARF, material: 'skin' });
  body.block(0.2, 0.2, 0.11, 0.04, { position: [0, 0.2, 0.18], color: LEATHER, material: 'skin' });
  tube(body, [0, 0.33, 0.19], [0, 0, Math.PI / 2], 0.045, 0.045, 0.24, 0x8a6a4a);

  const head = new MeshBuilder(123, { smooth: true }); // origem no pescoço
  ball(head, [0, 0.14, -0.01], [0.17, 0.15, 0.155], SKIN);
  ball(head, [0, 0.06, -0.08], [0.12, 0.07, 0.09], SKIN);
  cone(head, [0, 0.12, -0.19], [-1.75, 0, 0], 0.036, 0.13, SKIN_DARK);
  for (const side of [-1, 1]) {
    ball(head, [side * 0.066, 0.17, -0.138], [0.046, 0.05, 0.03], 0xfdf6d8, 'skin', 0);
    ball(head, [side * 0.062, 0.167, -0.167], [0.022, 0.028, 0.008], PUPIL, 'skin', 0);
    ball(head, [side * 0.055, 0.182, -0.174], [0.007, 0.007, 0.004], 0xffffff, 'eye', 0);
    ball(head, [side * 0.07, 0.235, -0.13], [0.062, 0.015, 0.025], SKIN_DARK);
    cone(head, [side * 0.29, 0.17, 0.02], [0, 0, side * -1.35], 0.065, 0.28, SKIN, 'skin', [1, 1, 0.45]);
    cone(head, [side * 0.27, 0.168, 0.0], [0, 0, side * -1.35], 0.035, 0.19, INNER, 'skin', [1, 1, 0.3]);
    cone(head, [side * 0.045, 0.045, -0.165], [0, 0, 0], 0.012, 0.038, TOOTH);
  }
  head.add(new THREE.TorusGeometry(0.052, 0.008, 4, 8, Math.PI), { position: [0, 0.065, -0.168], rotation: [0, 0, Math.PI], color: PUPIL, material: 'skin' });
  head.add(new THREE.SphereGeometry(0.182, 9, 5, 0, Math.PI * 2, 0, Math.PI * 0.42), { position: [0, 0.15, 0.015], rotation: [0.22, 0, 0], color: HOOD, material: 'skin', lumpy: 0.08 });
  cone(head, [0, 0.31, 0.12], [0.9, 0, 0], 0.09, 0.24, HOOD);
  head.add(new THREE.TorusGeometry(0.172, 0.016, 4, 14), { position: [0, 0.2, 0.0], rotation: [Math.PI / 2 + 0.22, 0, 0], color: SCARF, material: 'skin' });
  head.add(new THREE.TorusGeometry(0.028, 0.007, 4, 8), { position: [0.36, 0.12, 0.02], color: SCARF, material: 'metal' });

  const arm = new MeshBuilder(125, { smooth: true }); // origem no ombro; pende para baixo
  tube(arm, [0, -0.07, 0], [0, 0, 0], 0.048, 0.04, 0.15, TUNIC);
  tube(arm, [0, -0.21, -0.01], [0.15, 0, 0], 0.03, 0.036, 0.15, SKIN);
  ball(arm, [0, -0.31, -0.03], [0.048, 0.044, 0.05], SKIN);
  for (let i = -1; i <= 1; i++) ball(arm, [i * 0.024, -0.345, -0.05], [0.012, 0.025, 0.014], SKIN_DARK);

  const leg = new MeshBuilder(127, { smooth: true }); // origem na virilha
  tube(leg, [0, -0.09, 0], [0, 0, 0], 0.052, 0.04, 0.18, SKIN_DARK);
  tube(leg, [0, -0.21, 0], [0, 0, 0], 0.052, 0.058, 0.09, LEATHER);
  ball(leg, [0, -0.265, -0.045], [0.062, 0.035, 0.11], LEATHER);

  const lantern = new MeshBuilder(129, { smooth: true }); // origem na mão
  tube(lantern, [0, 0.14, 0], [0, 0, 0], 0.014, 0.018, 0.62, 0x6b4a2c);
  tube(lantern, [0, 0.45, -0.07], [-Math.PI / 2, 0, 0], 0.012, 0.012, 0.16, 0x6b4a2c);
  lantern.add(new THREE.TorusGeometry(0.025, 0.006, 4, 8), { position: [0, 0.42, -0.14], color: 0x8a7a5a, material: 'metal' });
  lantern.add(new THREE.OctahedronGeometry(0.058), { position: [0, 0.31, -0.14], scale: [1, 1.2, 1], color: 0xffc060, material: 'crystal_amber' });
  for (const y of [0.385, 0.235]) cone(lantern, [0, y, -0.14], [y > 0.3 ? 0 : Math.PI, 0, 0], 0.066, 0.05, 0x4a4652, 'metal');
  for (const [x, z] of [[0.052, 0], [-0.052, 0], [0, 0.052], [0, -0.052]]) tube(lantern, [x, 0.31, -0.14 + z], [0, 0, 0], 0.005, 0.005, 0.13, 0x4a4652, 'metal');

  return [body.build('companion_body'), head.build('companion_head'), arm.build('companion_arm'), leg.build('companion_leg'), lantern.build('companion_lantern')];
}
