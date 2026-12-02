import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const outPath = resolve(here, '../../packages/engine-cs/fixtures/js-numbers.json');

const MASK = (1n << 64n) - 1n;

function splitmix64(seed: bigint): () => bigint {
  let state = seed & MASK;
  return () => {
    state = (state + 0x9e3779b97f4a7c15n) & MASK;
    let z = state;
    z = ((z ^ (z >> 30n)) * 0xbf58476d1ce4e5b9n) & MASK;
    z = ((z ^ (z >> 27n)) * 0x94d049bb133111ebn) & MASK;
    return z ^ (z >> 31n);
  };
}

function bitsOf(value: number): string {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, value);
  return view.getBigUint64(0).toString(16).padStart(16, '0');
}

const inputs: number[] = [
  0,
  -0,
  1,
  -1,
  0.1 + 0.2,
  1e21,
  1e-7,
  123456789.125,
  2.5,
  -2.5,
  0.5,
  -0.5,
  1 / 3,
  2 ** 53,
  5e-324,
  1.7976931348623157e308,
  NaN,
  Infinity,
  -Infinity,
];

const next = splitmix64(0x1234abcdn);
for (let index = 0; index < 500; index++) {
  const mantissaBits = next() >> 11n;
  const mantissa = Number(mantissaBits) / 2 ** 53;
  const exponent = Number(next() % 61n) - 30;
  const sign = (next() & 1n) === 1n ? -1 : 1;
  inputs.push(sign * (1 + mantissa) * 2 ** exponent);
}

const entries = inputs.map((n) => ({
  bits: bitsOf(n),
  text: String(n),
  round: bitsOf(Math.round(n)),
}));

mkdirSync(dirname(outPath), { recursive: true });
writeFileSync(outPath, `${JSON.stringify(entries, null, 1)}\n`);
console.log(`wrote ${entries.length} entries to ${outPath}`);
