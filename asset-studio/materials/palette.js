import * as THREE from 'three';

// Os nomes dos materiais são o contrato com o Godot (ver game/scripts/MaterialLibrary.cs):
// lá eles são substituídos por materiais compartilhados.
const make = (name, extra = {}) => {
  const material = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.95, metalness: 0, ...extra });
  material.name = name;
  return material;
};

export const materials = {
  rock: make('rock'),
  metal: make('metal', { roughness: 0.6, metalness: 0.7 }),
  skin: make('skin', { roughness: 0.8 }),
  eye: make('eye', { emissive: new THREE.Color(0xffd83a) }),
  crystal_green: make('crystal_green', { emissive: new THREE.Color(0x3dffa0) }),
  crystal_amber: make('crystal_amber', { emissive: new THREE.Color(0xffa02e) }),
  crystal_purple: make('crystal_purple', { emissive: new THREE.Color(0x8a4dff) }),
};

export const colors = {
  wall: 0x4a4d57,
  wallDark: 0x2b2e3a,
  floor: 0x3a322c,
  ceiling: 0x23252f,
  moss: 0x44552f,
  stone: 0x5a5a64,
  earth: 0x3d2e22,
  purpleRock: 0x3a2a4a,
  metal: 0x5b4a3a,
  crystalGreen: 0x6dffc0,
  crystalAmber: 0xffc060,
  crystalPurple: 0xb080ff,
};
