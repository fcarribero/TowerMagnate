import { readdir, readFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const FOLDER = fileURLToPath(new URL('.', import.meta.url));
const FROZEN_PACKAGES = ['@tower-magnate/engine', '@tower-magnate/shared'];

/** The module names in the import and export-from lines of a source file. */
function importedModules(source: string): string[] {
  const pattern = /^\s*(?:import|export)\b[^'"]*?(?:from\s+)?['"]([^'"]+)['"]/gm;
  return [...source.matchAll(pattern)].map((match) => match[1] ?? '');
}

describe('towers-v2 imports', () => {
  it('reads the module names of import lines', () => {
    expect(
      importedModules(
        "import pg from 'pg';\nimport type { A } from '@tower-magnate/shared';\nimport './side';\n",
      ),
    ).toEqual(['pg', '@tower-magnate/shared', './side']);
  });

  it('nothing under src/towers-v2 imports the TypeScript engine or shared packages', async () => {
    const files = (await readdir(FOLDER)).filter((name) => name.endsWith('.ts'));
    expect(files).toContain('routes.ts');
    for (const file of files) {
      const source = await readFile(new URL(file, import.meta.url), 'utf8');
      const frozen = importedModules(source).filter((name) =>
        FROZEN_PACKAGES.some((pkg) => name === pkg || name.startsWith(`${pkg}/`)),
      );
      expect(frozen, file).toEqual([]);
    }
  });
});
