import { readFileSync } from 'node:fs';
import { build } from 'esbuild';

const manifest = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));

// Runtime dependencies stay in node_modules: several of them load optional or
// native modules at runtime, which a bundle cannot resolve.
const installedDependencies = Object.keys(manifest.dependencies ?? {});

await build({
  entryPoints: ['src/main.ts'],
  outfile: 'build/main.js',
  bundle: true,
  platform: 'node',
  format: 'esm',
  target: 'node22',
  external: installedDependencies,
  logLevel: 'info',
});
