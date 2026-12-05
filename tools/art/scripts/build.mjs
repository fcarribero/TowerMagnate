import { existsSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { buildArt, drawGroups } from '../src/build.mjs';
import { groups } from '../src/groups/index.mjs';
import { atlasManifestSource } from '../src/manifest.mjs';
import { stressPaletteSource } from '../src/stressPalette.mjs';

const defaultOutput = fileURLToPath(new URL('../../../assets', import.meta.url));
const defaultManifest = fileURLToPath(
  new URL('../../../apps/web/src/render/atlasManifest.ts', import.meta.url),
);
const defaultStressPalette = fileURLToPath(
  new URL('../../../apps/web/src/render/stressPalette.ts', import.meta.url),
);
const outputRoot = resolve(process.argv[2] ?? defaultOutput);
const manifestPath = resolve(process.argv[3] ?? defaultManifest);
const stressPalettePath = resolve(process.argv[4] ?? defaultStressPalette);

const written = buildArt(groups, outputRoot);
console.log(`Wrote ${written.length} files under ${outputRoot}`);

// The web client that read these two files is gone; they are written only when their folder exists.
if (existsSync(dirname(manifestPath))) {
  writeFileSync(manifestPath, atlasManifestSource(drawGroups(groups)));
  console.log(`Wrote the atlas manifest to ${manifestPath}`);
}

if (existsSync(dirname(stressPalettePath))) {
  writeFileSync(stressPalettePath, stressPaletteSource());
  console.log(`Wrote the stress palette to ${stressPalettePath}`);
}
