// Adereços e marcos: dão identidade a cada região do labirinto. Sem colisão, ficam junto às paredes.
// Origem no chão, encostado na parede; frente = +Z.
import * as THREE from 'three';
import { MeshBuilder } from './lib/mesh-builder.js';
import { colors } from '../materials/palette.js';

export function buildProps() {
  const mushrooms = new MeshBuilder(71);
  mushrooms.defaultMaterial = 'skin';
  for (const [x, z, h, r, cap] of [[0, 0.35, 1.9, 0.55, 0xd9488a], [-0.7, 0.3, 1.0, 0.32, 0xe8863c], [0.65, 0.4, 0.6, 0.24, 0xd9488a]]) {
    mushrooms.add(new THREE.CylinderGeometry(r * 0.22, r * 0.34, h, 6), { position: [x, h / 2, z], color: 0xcfc4a0, lumpy: 0.15 });
    mushrooms.add(new THREE.SphereGeometry(r, 8, 4, 0, Math.PI * 2, 0, Math.PI / 2), { position: [x, h - 0.05, z], scale: [1, 0.7, 1], color: cap, lumpy: 0.15 });
    for (let i = 0; i < 4; i++) {
      const a = i * 1.7;
      mushrooms.add(new THREE.OctahedronGeometry(r * 0.12), { position: [x + Math.cos(a) * r * 0.65, h + r * 0.42, z + Math.sin(a) * r * 0.65], color: colors.crystalGreen, material: 'crystal_green' });
    }
  }

  // Lamelas sob os chapéus e cogumelinhos no pé.
  for (const [x, z, h, r] of [[0, 0.35, 1.9, 0.55], [-0.7, 0.3, 1.0, 0.32], [0.65, 0.4, 0.6, 0.24]]) {
    mushrooms.add(new THREE.CylinderGeometry(r * 0.97, r * 0.3, r * 0.2, 12), { position: [x, h - 0.14, z], color: 0x7a3a5a });
    mushrooms.add(new THREE.TorusGeometry(r * 0.28, r * 0.05, 4, 8), { position: [x, h * 0.62, z], rotation: [Math.PI / 2, 0, 0], color: 0xe6dcb8 });
  }
  for (const [x, z, h] of [[-0.3, 0.75, 0.22], [0.2, 0.8, 0.3], [0.95, 0.55, 0.18], [-1.0, 0.55, 0.26]]) {
    mushrooms.add(new THREE.CylinderGeometry(0.025, 0.04, h, 5), { position: [x, h / 2, z], color: 0xcfc4a0 });
    mushrooms.add(new THREE.SphereGeometry(0.1, 7, 3, 0, Math.PI * 2, 0, Math.PI / 2), { position: [x, h - 0.01, z], scale: [1, 0.8, 1], color: 0xe8863c, lumpy: 0.15 });
  }

  const roots = new MeshBuilder(73);
  roots.defaultMaterial = 'skin';
  for (let i = 0; i < 6; i++) {
    let point = new THREE.Vector3((roots.random() - 0.5) * 2.6, 6, 0.05);
    for (let j = 0; j < 6; j++) {
      const next = new THREE.Vector3(point.x + (roots.random() - 0.5) * 0.7, point.y - 1, 0.1 + roots.random() * 0.3);
      const direction = next.clone().sub(point);
      const euler = new THREE.Euler().setFromQuaternion(new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, 1, 0), direction.clone().normalize()));
      const radius = 0.14 * (1 - j / 8);
      roots.add(new THREE.CylinderGeometry(radius, radius * 1.2, direction.length() * 1.1, 5), {
        position: point.clone().add(next).multiplyScalar(0.5).toArray(), rotation: [euler.x, euler.y, euler.z], color: 0x6a4a34,
      });
      point = next;
    }
  }

  const bones = new MeshBuilder(79);
  bones.defaultMaterial = 'skin';
  for (let i = 0; i < 14; i++) {
    bones.add(new THREE.CylinderGeometry(0.035, 0.05, 0.4 + bones.random() * 0.4, 5), {
      position: [(bones.random() - 0.5) * 1.8, 0.05 + bones.random() * 0.2, 0.2 + bones.random() * 0.4],
      rotation: [Math.PI / 2 + (bones.random() - 0.5), bones.random() * 3, 0], color: 0xd8cfae,
    });
  }
  for (const [x, y] of [[0, 0.36], [0.5, 0.16]]) {
    bones.add(new THREE.IcosahedronGeometry(0.17, 1), { position: [x, y, 0.42], color: 0xe2d9b8, lumpy: 0.15 });
    for (const side of [-1, 1]) bones.add(new THREE.OctahedronGeometry(0.045), { position: [x + side * 0.065, y + 0.02, 0.57], color: 0x151018 });
  }

  // Costelas e mandíbulas.
  for (let i = 0; i < 5; i++) {
    bones.add(new THREE.TorusGeometry(0.2 - Math.abs(i - 2) * 0.025, 0.018, 4, 8, Math.PI), { position: [-0.62 + i * 0.09, 0.03, 0.34], rotation: [0, Math.PI / 2, 0], color: 0xd8cfae });
  }
  for (const [x, y] of [[0, 0.36], [0.5, 0.16]]) {
    bones.block(0.17, 0.06, 0.1, 0.02, { position: [x, y - 0.15, 0.49], color: 0xcfc6a4, material: 'skin' });
    for (let i = -2; i <= 2; i++) bones.add(new THREE.ConeGeometry(0.012, 0.04, 4), { position: [x + i * 0.03, y - 0.105, 0.54], color: 0xf0e8cc });
  }

  // Cara de pedra gigante: o marco mais fácil de lembrar.
  const idol = new MeshBuilder(83);
  idol.add(new THREE.CylinderGeometry(0.8, 1.1, 3.8, 6), { position: [0, 1.9, 0.1], scale: [1.15, 1, 0.5], color: 0x7a6a86, lumpy: 0.12 });
  for (const side of [-1, 1]) {
    idol.add(new THREE.IcosahedronGeometry(0.28, 0), { position: [side * 0.38, 2.75, 0.55], color: colors.crystalAmber, material: 'crystal_amber' });
    idol.add(new THREE.BoxGeometry(0.75, 0.2, 0.3), { position: [side * 0.4, 3.15, 0.55], rotation: [0, 0, side * 0.35], color: 0x4d4058 });
    idol.add(new THREE.ConeGeometry(0.2, 1.1, 5), { position: [side * 0.75, 4.1, 0.2], rotation: [0, 0, side * -0.5], color: 0xd8cfae });
  }
  idol.add(new THREE.ConeGeometry(0.24, 0.9, 4), { position: [0, 2.2, 0.65], rotation: [0.25, 0, 0], color: 0x6a5a76 });
  idol.add(new THREE.BoxGeometry(1.1, 0.4, 0.2), { position: [0, 1.3, 0.6], color: 0x151018 });
  for (let i = -2; i <= 2; i++) idol.add(new THREE.ConeGeometry(0.07, 0.24, 4), { position: [i * 0.22, 1.42, 0.72], rotation: [Math.PI, 0, 0], color: 0xd8cfae });

  for (let i = -1; i <= 1; i++) idol.add(new THREE.ConeGeometry(0.07, 0.2, 4), { position: [i * 0.24, 1.19, 0.72], color: 0xd8cfae });
  idol.block(2.3, 0.3, 0.9, 0.08, { position: [0, 0.15, 0.2], color: 0x5a4a66 });
  idol.block(1.9, 0.2, 0.7, 0.06, { position: [0, 3.55, 0.15], color: 0x5a4a66 });
  idol.add(new THREE.OctahedronGeometry(0.13), { position: [0, 3.55, 0.52], scale: [1, 1.4, 0.6], color: colors.crystalPurple, material: 'crystal_purple' });

  return [mushrooms.build('prop_mushrooms'), roots.build('prop_roots'), bones.build('prop_bones'), idol.build('prop_idol')];
}
