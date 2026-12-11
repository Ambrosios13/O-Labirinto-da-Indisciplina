import { writeFile, mkdir } from 'node:fs/promises';
import path from 'node:path';
import { GLTFExporter } from 'three/examples/jsm/exporters/GLTFExporter.js';

// O GLTFExporter foi feito para o navegador e usa FileReader; o Node só tem Blob.
globalThis.FileReader ??= class {
  readAsArrayBuffer(blob) {
    blob.arrayBuffer().then((result) => { this.result = result; this.onloadend?.(); });
  }
};

export async function exportGlb(object, file) {
  const buffer = await new GLTFExporter().parseAsync(object, { binary: true });
  await mkdir(path.dirname(file), { recursive: true });
  await writeFile(file, Buffer.from(buffer));
}
