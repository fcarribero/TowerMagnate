/**
 * Deterministic cos, log and exp built only from + - * /, Math.floor and comparisons, so the
 * TypeScript and C# engines give the same bits. The C# port (DetMath.cs) copies these line by
 * line: same constants, same operation order. They are close to Math.* (see det-math.test.ts)
 * but are not meant to be a perfect libm.
 */

const PI = 3.141592653589793;
const TWO_PI = 6.283185307179586;
const HALF_PI = 1.5707963267948966;
const LN2 = 0.6931471805599453;
const SQRT2 = 1.4142135623730951;
const COS_TERMS = 12;
const LOG_TERMS = 14;
const EXP_TERMS = 18;

export function detCos(x: number): number {
  if (x !== x || x === Infinity || x === -Infinity) return NaN;
  let r = x < 0 ? -x : x;
  r = r - Math.floor(r / TWO_PI) * TWO_PI;
  if (r > PI) r = TWO_PI - r;
  let sign = 1;
  if (r > HALF_PI) {
    r = PI - r;
    sign = -1;
  }
  const r2 = r * r;
  let acc = 1;
  for (let n = COS_TERMS; n >= 1; n--) {
    acc = 1 - (acc * r2) / ((2 * n - 1) * (2 * n));
  }
  return sign * acc;
}

export function detLog(x: number): number {
  if (x !== x || x < 0) return NaN;
  if (x === 0) return -Infinity;
  if (x === Infinity) return Infinity;
  let m = x;
  let e = 0;
  while (m >= 2) {
    m = m / 2;
    e = e + 1;
  }
  while (m < 1) {
    m = m * 2;
    e = e - 1;
  }
  if (m > SQRT2) {
    m = m / 2;
    e = e + 1;
  }
  const s = (m - 1) / (m + 1);
  const s2 = s * s;
  let sum = 0;
  for (let n = LOG_TERMS; n >= 0; n--) {
    sum = sum * s2 + 1 / (2 * n + 1);
  }
  return 2 * s * sum + e * LN2;
}

export function detExp(x: number): number {
  if (x !== x) return NaN;
  if (x > 709) return Infinity;
  if (x < -745) return 0;
  const k = Math.floor(x / LN2 + 0.5);
  const r = x - k * LN2;
  let acc = 1;
  for (let n = EXP_TERMS; n >= 1; n--) {
    acc = 1 + (acc * r) / n;
  }
  let p = 1;
  if (k >= 0) {
    for (let i = 0; i < k; i++) p = p * 2;
  } else {
    for (let i = 0; i < -k; i++) p = p * 0.5;
  }
  return acc * p;
}
