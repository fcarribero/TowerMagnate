import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRng, nextUint32 } from '../../packages/engine/src/rng';
import { detCos, detExp, detLog } from '../../packages/shared/src/det-math';

const here = dirname(fileURLToPath(import.meta.url));
const outPath = resolve(here, '../../packages/engine-cs/fixtures/js-numbers.json');

const detPath = resolve(here, '../../packages/engine-cs/fixtures/det-math.json');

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
  1e-6,
  1.5e-6,
  999999999999999900000,
  123456789012345680000,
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

const DET_COUNT = 2000;
const detNext = splitmix64(0x5eed0002n);
function unit(): number {
  return Number(detNext() >> 11n) / 2 ** 53;
}
const detFixtures = {
  cos: Array.from({ length: DET_COUNT }, () => {
    const x = (unit() * 2 - 1) * 100;
    return { x: bitsOf(x), y: bitsOf(detCos(x)) };
  }),
  log: Array.from({ length: DET_COUNT }, () => {
    const x = 10 ** (unit() * 24 - 12);
    return { x: bitsOf(x), y: bitsOf(detLog(x)) };
  }),
  exp: Array.from({ length: DET_COUNT }, () => {
    const x = (unit() * 2 - 1) * 100;
    return { x: bitsOf(x), y: bitsOf(detExp(x)) };
  }),
};
for (const x of [0, -0, 1, -1, Math.PI, 1e-300, 709, -745]) {
  detFixtures.cos.push({ x: bitsOf(x), y: bitsOf(detCos(x)) });
  detFixtures.exp.push({ x: bitsOf(x), y: bitsOf(detExp(x)) });
}
for (const x of [1, 2, 0.5, Math.E, 1e-300, 1e300]) {
  detFixtures.log.push({ x: bitsOf(x), y: bitsOf(detLog(x)) });
}
writeFileSync(detPath, `${JSON.stringify(detFixtures)}
`);
console.log(`wrote det-math fixtures to ${detPath}`);

const rngPath = resolve(here, '../../packages/engine-cs/fixtures/rng-draws.json');
const rngState = createRng(12345);
const rngDraws = Array.from({ length: 1000 }, () => nextUint32(rngState));
writeFileSync(rngPath, `${JSON.stringify({ seed: 12345, draws: rngDraws })}
`);
console.log(`wrote ${rngDraws.length} rng draws to ${rngPath}`);
