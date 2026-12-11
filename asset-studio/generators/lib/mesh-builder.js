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
  const more = (n) => Math.round(n * (rock ? 1.6 : 2));
  switch (geometry.type) {
    case 'IcosahedronGeometry':
      return new THREE.IcosahedronGeometry(p.radius, p.detail + 1);
    case 'ConeGeometry':
      return new THREE.ConeGeometry(p.radius, p.height, p.radialSegments + (rock ? 3 : 4), rock ? 3 : 2);
    case 'CylinderGeometry':
      // Pilares de pedra ganham anéis na altura: a deformação vira pedra lascada, não um tubo liso.
      return new THREE.CylinderGeometry(p.radiusTop, p.radiusBottom, p.height, more(p.radialSegments),
        rock ? Math.max(3, Math.round(p.height / 1.2)) : p.radialSegments < 8 ? 2 : 1, p.openEnded, p.thetaStart, p.thetaLength);
    case 'TorusGeometry':
      return new THREE.TorusGeometry(p.radius, p.tube, p.radialSegments + 2, more(p.tubularSegments), p.arc);
    case 'SphereGeometry':
      return new THREE.SphereGeometry(p.radius, more(p.widthSegments), more(p.heightSegments), p.phiStart, p.phiLength, p.thetaStart, p.thetaLength);
    default:
      return geometry;
  }
}

/**
 * Normais suaves com quinas: cada vértice faz a média das faces vizinhas (no mesmo ponto)
 * que não dobram mais que `crease`. Precisão de 0,1 mm, para os detalhes miúdos dos rostos.
 */
function creasedNormals(geometry, crease) {
  const position = geometry.getAttribute('position');
  const limit = Math.cos(crease);
  const faces = [], byPoint = new Map();
  const key = (i) => `${Math.round(position.getX(i) * 1e4)},${Math.round(position.getY(i) * 1e4)},${Math.round(position.getZ(i) * 1e4)}`;
  const a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3();
  for (let i = 0; i < position.count; i += 3) {
    a.fromBufferAttribute(position, i); b.fromBufferAttribute(position, i + 1); c.fromBufferAttribute(position, i + 2);
    const normal = new THREE.Vector3().crossVectors(c.clone().sub(b), a.clone().sub(b));
    const area = normal.length();
    faces.push(area > 0 ? normal.divideScalar(area) : normal);
    for (let k = 0; k < 3; k++) {
      const id = key(i + k);
      if (!byPoint.has(id)) byPoint.set(id, []);
      byPoint.get(id).push(i / 3);
    }
  }
  const normals = new Float32Array(position.count * 3), sum = new THREE.Vector3();
  for (let i = 0; i < position.count; i++) {
    const own = faces[Math.floor(i / 3)];
    sum.set(0, 0, 0);
    for (const face of byPoint.get(key(i))) if (faces[face].dot(own) >= limit) sum.add(faces[face]);
    if (sum.lengthSq() === 0) sum.copy(own);
    sum.normalize();
    normals.set([sum.x, sum.y, sum.z], i * 3);
  }
  geometry.setAttribute('normal', new THREE.BufferAttribute(normals, 3));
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
  /** smooth: personagens. Normais suaves (quinas acima de 45° continuam vivas) e quase sem variação de tom. */
  constructor(seed, { smooth = false } = {}) {
    this.smooth = smooth;
    this.random = makeRandom(seed);
    this.buckets = new Map();
  }

  triangle(a, b, c, color, material = 'rock', jitter = 0.18) {
    let bucket = this.buckets.get(material);
    if (!bucket) this.buckets.set(material, (bucket = { positions: [], colors: [] }));
    if (this.smooth) jitter = 0.04;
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
    // Grade grossa: a forma das pedras grandes (mesmos sorteios de antes).
    const coarse = [];
    for (let i = 0; i <= segU; i++) {
      coarse.push([]);
      for (let j = 0; j <= segV; j++) {
        const edge = i === 0 || j === 0 || i === segU || j === segV;
        coarse[i].push({
          push: edge ? 0 : this.random() * depth,
          slideU: edge ? 0 : ((this.random() - 0.5) * 0.6) / segU,
          slideV: edge ? 0 : ((this.random() - 0.5) * 0.6) / segV,
        });
      }
    }
    // Grade fina (2x): interpola a grossa e acrescenta relevo miúdo; as bordas seguem planas para encaixar.
    const fine = 2, fu = segU * fine, fv = segV * fine;
    const lerp = (a, b, t) => a + (b - a) * t;
    const grid = [];
    for (let i = 0; i <= fu; i++) {
      grid.push([]);
      for (let j = 0; j <= fv; j++) {
        const ci = Math.min(Math.floor(i / fine), segU - 1), cj = Math.min(Math.floor(j / fine), segV - 1);
        const ti = i / fine - ci, tj = j / fine - cj;
        const at = (key) => lerp(lerp(coarse[ci][cj][key], coarse[ci + 1][cj][key], ti), lerp(coarse[ci][cj + 1][key], coarse[ci + 1][cj + 1][key], ti), tj);
        const edge = i === 0 || j === 0 || i === fu || j === fv;
        const detail = edge ? 0 : (this.random() - 0.35) * depth * 0.28;
        grid[i].push(
          origin.clone()
            .addScaledVector(u, i / fu + at('slideU'))
            .addScaledVector(v, j / fv + at('slideV'))
            .addScaledVector(inward, -Math.max(0, at('push') + detail)),
        );
      }
    }
    const flip = new THREE.Vector3().crossVectors(u, v).dot(inward) < 0;
    const face = (a, b, c) => {
      if (flip) this.triangle(a, c, b, color);
      else this.triangle(a, b, c, color);
    };
    for (let i = 0; i < fu; i++) {
      for (let j = 0; j < fv; j++) {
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
    this.add(new RoundedBoxGeometry(width, height, depth, 3, radius), options);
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
    if (this.smooth) creasedNormals(geometry, Math.PI / 4);
    const mesh = new THREE.Mesh(geometry, used.length === 1 ? used[0] : used);
    if (used.length === 1) geometry.clearGroups();
    mesh.name = name;
    return mesh;
  }
}
