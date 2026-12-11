import * as THREE from 'three';
import { MeshBuilder } from './lib/mesh-builder.js';
import { colors } from '../materials/palette.js';

const CELL = 10, HALF_CELL = CELL / 2, HALF_WIDTH = 2.5, HEIGHT = 6;
const v3 = (x, y, z) => new THREE.Vector3(x, y, z);
const UP = v3(0, 1, 0);

// Bits de abertura, iguais aos de MazeLayout.cs. Norte = -Z.
export const N = 1, E = 2, S = 4, W = 8;

/** Orientação canônica de cada módulo; o Godot só gira em passos de 90 graus. */
export const MODULES = {
  corridor_deadend: N,
  corridor_straight: N | S,
  corridor_corner: N | E,
  corridor_tjunction: N | E | W,
  corridor_cross: N | E | S | W,
};

export function buildCorridor(name, mask, seed) {
  const builder = new MeshBuilder(seed);
  const wall = (from, along, inward) =>
    builder.rockSurface({ origin: from, u: along, v: v3(0, HEIGHT, 0), inward, depth: 0.7, color: colors.wall });
  const slab = (x, z, width, length) => {
    builder.rockSurface({ origin: v3(x, 0, z), u: v3(width, 0, 0), v: v3(0, 0, length), inward: UP, depth: 0, color: colors.floor, cell: 1.25 });
    builder.rockSurface({ origin: v3(x, HEIGHT, z), u: v3(width, 0, 0), v: v3(0, 0, length), inward: v3(0, -1, 0), depth: 0.9, color: colors.ceiling });
  };

  // Quadrado central.
  slab(-HALF_WIDTH, -HALF_WIDTH, HALF_WIDTH * 2, HALF_WIDTH * 2);

  // Para cada lado: um braço aberto até a borda da célula, ou uma parede fechando o centro.
  [N, E, S, W].forEach((side, quarter) => {
    // Tudo é calculado para o Norte e depois girado.
    const turn = (p) => p.clone().applyAxisAngle(UP, -quarter * Math.PI / 2).round3();
    const piece = (from, along, inward) => wall(turn(from), turn(along), turn(inward));
    if (mask & side) {
      const length = HALF_CELL - HALF_WIDTH;
      piece(v3(-HALF_WIDTH, 0, -HALF_CELL), v3(0, 0, length), v3(1, 0, 0));
      piece(v3(HALF_WIDTH, 0, -HALF_CELL), v3(0, 0, length), v3(-1, 0, 0));
      const a = turn(v3(-HALF_WIDTH, 0, -HALF_CELL)), b = turn(v3(HALF_WIDTH, 0, -HALF_WIDTH));
      slab(Math.min(a.x, b.x), Math.min(a.z, b.z), Math.abs(a.x - b.x), Math.abs(a.z - b.z));
    } else {
      piece(v3(-HALF_WIDTH, 0, -HALF_WIDTH), v3(HALF_WIDTH * 2, 0, 0), v3(0, 0, 1));
    }
  });

  // Pedras soltas junto às paredes (decoração, sem colisão).
  for (let i = 0; i < 5; i++) {
    const sx = builder.random() < 0.5 ? -1 : 1, sz = builder.random() < 0.5 ? -1 : 1;
    builder.boulder(sx * (2.25 + builder.random() * 0.2), 0.08, sz * (2.25 + builder.random() * 0.2), 0.16 + builder.random() * 0.22);
  }
  for (let i = 0; i < 22; i++) {
    const sx = builder.random() < 0.5 ? -1 : 1, sz = builder.random() < 0.5 ? -1 : 1;
    builder.boulder(sx * (1.55 + builder.random() * 0.85), 0.01, sz * (1.55 + builder.random() * 0.85), 0.035 + builder.random() * 0.06);
  }
  for (let i = 0; i < 6; i++) {
    const length = 0.25 + builder.random() * 0.65;
    builder.add(new THREE.ConeGeometry(0.1 + builder.random() * 0.14, length, 5), {
      position: [(builder.random() - 0.5) * 4, HEIGHT + 0.25 - length / 2, (builder.random() - 0.5) * 4],
      rotation: [Math.PI, 0, 0],
      color: colors.wallDark,
      lumpy: 0.25,
    });
  }
  return builder.build(name);
}

THREE.Vector3.prototype.round3 = function () {
  this.x = Math.round(this.x * 1000) / 1000;
  this.y = Math.round(this.y * 1000) / 1000;
  this.z = Math.round(this.z * 1000) / 1000;
  return this;
};
