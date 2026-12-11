import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { materials, colors } from '../../materials/palette.js';

/**
 * Refino "levemente high poly": mais lados nas peças orgânicas, de metal e nas pedras soltas.
 * Cristais, gemas e as colunas de poucas faces ficam como estão, porque a faceta é o desenho.
 */
function refine(geometry, material) {
  if (material.startsWith('crystal')) return geometry;
  const p = geometry.parameters, rock = material === 'rock';
  const more = (n) => Math.round(n * 1.6);
  switch (geometry.type) {
    case 'IcosahedronGeometry':
      return new THREE.IcosahedronGeometry(p.radius, p.detail + 1);
    case 'ConeGeometry':
      if (rock && p.radius > 1) return geometry;
      return new THREE.ConeGeometry(p.radius, p.height, p.radialSegments + (rock ? 2 : 3), 2);
    case 'CylinderGeometry':
      // Em pedra, só os cilindros com muitos lados (pedestais); pilares e monólito não.
      if (rock && p.radialSegments < 8) return geometry;
      return new THREE.CylinderGeometry(p.radiusTop, p.radiusBottom, p.height, more(p.radialSegments), p.radialSegments < 8 ? 2 : 1, p.openEnded, p.thetaStart, p.thetaLength);
    case 'TorusGeometry':
      return new THREE.TorusGeometry(p.radius, p.tube, p.radialSegments + 2, more(p.tubularSegments), p.arc);
    case 'SphereGeometry':
      return new THREE.SphereGeometry(p.radius, more(p.widthSegments), more(p.heightSegments), p.phiStart, p.phiLength, p.thetaStart, p.thetaLength);
    default:
      return geometry;
  }
}

export function makeRandom(seed) {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let t = state;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/**
 * Acumula triângulos por material e gera UMA malha com várias superfícies.
 * A geometria não é indexada: cada triângulo tem normal própria, o que dá o visual
 * facetado (glTF não transporta a opção "flatShading").
 */
export class MeshBuilder {
  constructor(seed) {
    this.random = makeRandom(seed);
    this.buckets = new Map();
  }

  triangle(a, b, c, color, material = 'rock', jitter = 0.18) {
    let bucket = this.buckets.get(material);
    if (!bucket) this.buckets.set(material, (bucket = { positions: [], colors: [] }));
    const shade = 1 - jitter / 2 + this.random() * jitter;
    const tint = new THREE.Color(color).multiplyScalar(shade);
    for (const v of [a, b, c]) {
      bucket.positions.push(v.x, v.y, v.z);
      bucket.colors.push(tint.r, tint.g, tint.b);
    }
  }

  /**
   * Parede, piso ou teto rochoso. A face aponta para `inward`; o relevo recua no sentido
   * contrário (para dentro da pedra) e zera nas bordas, para os módulos se encaixarem.
   */
  rockSurface({ origin, u, v, inward, depth = 0.6, color, cell = 1.2 }) {
    const segU = Math.max(2, Math.round(u.length() / (cell * 0.82)));
    const segV = Math.max(2, Math.round(v.length() / (cell * 0.82)));
    const grid = [];
    for (let i = 0; i <= segU; i++) {
      grid.push([]);
      for (let j = 0; j <= segV; j++) {
        const edge = i === 0 || j === 0 || i === segU || j === segV;
        const push = edge ? 0 : this.random() * depth;
        const slideU = edge ? 0 : ((this.random() - 0.5) * 0.6) / segU;
        const slideV = edge ? 0 : ((this.random() - 0.5) * 0.6) / segV;
        grid[i].push(
          origin.clone()
            .addScaledVector(u, i / segU + slideU)
            .addScaledVector(v, j / segV + slideV)
            .addScaledVector(inward, -push),
        );
      }
    }
    const flip = new THREE.Vector3().crossVectors(u, v).dot(inward) < 0;
    const face = (a, b, c) => {
      if ((a.y + b.y + c.y) / 3 < 1.4) this.random(); // mantém a sequência de sorteios
      if (flip) this.triangle(a, c, b, color);
      else this.triangle(a, b, c, color);
    };
    for (let i = 0; i < segU; i++) {
      for (let j = 0; j < segV; j++) {
        const a = grid[i][j], b = grid[i + 1][j], c = grid[i + 1][j + 1], d = grid[i][j + 1];
        if (this.random() < 0.5) { face(a, b, c); face(a, c, d); }
        else { face(a, b, d); face(b, c, d); }
      }
    }
  }

  /** Insere uma geometria do Three.js (primitiva) já transformada. */
  add(geometry, { position = [0, 0, 0], rotation = [0, 0, 0], scale = [1, 1, 1], color, material = this.defaultMaterial ?? 'rock', lumpy = 0 }) {
    const refined = refine(geometry, material);
    // Com mais vértices, a mesma deformação ficaria encaroçada.
    if (refined !== geometry) lumpy *= 0.6;
    const source = refined.index ? refined.toNonIndexed() : refined.clone();
    const matrix = new THREE.Matrix4().compose(
      new THREE.Vector3(...position),
      new THREE.Quaternion().setFromEuler(new THREE.Euler(...rotation)),
      new THREE.Vector3(...scale),
    );
    const attribute = source.getAttribute('position');
    const offsets = new Map(); // vértices coincidentes recebem a mesma deformação
    const vertex = (index) => {
      const p = new THREE.Vector3().fromBufferAttribute(attribute, index);
      if (lumpy > 0) {
        const key = `${p.x.toFixed(3)},${p.y.toFixed(3)},${p.z.toFixed(3)}`;
        if (!offsets.has(key)) offsets.set(key, 1 + (this.random() - 0.5) * lumpy);
        p.multiplyScalar(offsets.get(key));
      }
      return p.applyMatrix4(matrix);
    };
    for (let i = 0; i < attribute.count; i += 3) {
      this.triangle(vertex(i), vertex(i + 1), vertex(i + 2), color, material);
    }
  }

  /** Placa recortada com chanfro. Os pontos são (z, y); a espessura é no eixo X. */
  plate(points, { thickness = 0.02, bevel = 0.006, position = [0, 0, 0], color, material = 'metal' }) {
    const shape = new THREE.Shape(points.map(([z, y]) => new THREE.Vector2(z, y)));
    const geometry = new THREE.ExtrudeGeometry(shape, { depth: thickness, bevelThickness: bevel, bevelSize: bevel, bevelSegments: 2 });
    geometry.translate(0, 0, -thickness / 2);
    geometry.rotateY(-Math.PI / 2); // o X do desenho vira o Z do mundo
    this.add(geometry, { position, color, material });
  }

  /** Caixa com as quinas lascadas. */
  block(width, height, depth, radius, options) {
    this.add(new RoundedBoxGeometry(width, height, depth, 2, radius), options);
  }

  boulder(x, y, z, radius, color = colors.stone) {
    this.add(new THREE.IcosahedronGeometry(radius, 0), {
      position: [x, y, z],
      rotation: [this.random() * 3, this.random() * 3, this.random() * 3],
      scale: [1, 0.6 + this.random() * 0.5, 1],
      color,
      lumpy: 0.5,
    });
  }

  crystalCluster(x, y, z, size, kind = 'crystal_green') {
    const color = { crystal_green: colors.crystalGreen, crystal_amber: colors.crystalAmber, crystal_purple: colors.crystalPurple }[kind];
    for (let i = 0; i < 4; i++) {
      const height = size * (0.5 + this.random() * 0.8);
      this.add(new THREE.ConeGeometry(size * 0.18, height, 5), {
        position: [x + (this.random() - 0.5) * size * 0.5, y + height * 0.4, z + (this.random() - 0.5) * size * 0.5],
        rotation: [(this.random() - 0.5) * 0.8, 0, (this.random() - 0.5) * 0.8],
        color,
        material: kind,
      });
    }
  }

  build(name) {
    const positions = [], vertexColors = [], used = [];
    const geometry = new THREE.BufferGeometry();
    for (const [material, bucket] of this.buckets) {
      geometry.addGroup(positions.length / 3, bucket.positions.length / 3, used.length);
      used.push(materials[material]);
      for (const value of bucket.positions) positions.push(value);
      for (const value of bucket.colors) vertexColors.push(value);
    }
    geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
    geometry.setAttribute('color', new THREE.Float32BufferAttribute(vertexColors, 3));
    geometry.computeVertexNormals();
    const mesh = new THREE.Mesh(geometry, used.length === 1 ? used[0] : used);
    if (used.length === 1) geometry.clearGroups();
    mesh.name = name;
    return mesh;
  }
}
