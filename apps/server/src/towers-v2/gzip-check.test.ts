import { gzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import { checkGzip, MAX_UNZIPPED_BYTES } from './gzip-check';

describe('checkGzip', () => {
  it('accepts whole gzip of any text without reading it', async () => {
    expect(await checkGzip(gzipSync('{"schemaVersion":1}'))).toBe('ok');
    expect(await checkGzip(gzipSync('not json at all'))).toBe('ok');
  });

  it('refuses bytes that do not start with the gzip magic', async () => {
    expect(await checkGzip(Buffer.from('plain text'))).toBe('invalid');
    expect(await checkGzip(Buffer.alloc(0))).toBe('invalid');
    expect(await checkGzip(Buffer.from([0x1f]))).toBe('invalid');
  });

  it('refuses truncated gzip', async () => {
    const whole = gzipSync('x'.repeat(10_000));
    expect(await checkGzip(whole.subarray(0, whole.length - 8))).toBe('invalid');
    expect(await checkGzip(whole.subarray(0, 12))).toBe('invalid');
  });

  it('refuses gzip with a corrupt body', async () => {
    const corrupt = Buffer.from(gzipSync('y'.repeat(10_000)));
    const at = corrupt.length - 6;
    corrupt[at] = (corrupt[at] ?? 0) ^ 0xff;
    expect(await checkGzip(corrupt)).toBe('invalid');
  });

  it('answers tooLarge past the unzipped cap', async () => {
    expect(await checkGzip(gzipSync(Buffer.alloc(MAX_UNZIPPED_BYTES + 1, 'a')))).toBe('tooLarge');
    expect(await checkGzip(gzipSync(Buffer.alloc(MAX_UNZIPPED_BYTES, 'a')))).toBe('ok');
  });
});
