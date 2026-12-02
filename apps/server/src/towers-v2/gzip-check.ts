import { promisify } from 'node:util';
import { gunzip } from 'node:zlib';

/** The most an uploaded save may unzip to, the same cap the web save route has. */
export const MAX_UNZIPPED_BYTES = 32 * 1024 * 1024;

export type GzipCheck = 'ok' | 'invalid' | 'tooLarge';

const gunzipAsync = promisify(gunzip);

/**
 * Checks that the bytes are one whole gzip stream that unzips to at most MAX_UNZIPPED_BYTES.
 * The unzipped bytes are thrown away: the server never reads the save itself.
 */
export async function checkGzip(bytes: Buffer): Promise<GzipCheck> {
  if (bytes.length < 2 || bytes[0] !== 0x1f || bytes[1] !== 0x8b) {
    return 'invalid';
  }
  try {
    await gunzipAsync(bytes, { maxOutputLength: MAX_UNZIPPED_BYTES });
    return 'ok';
  } catch (error) {
    return isOutputTooLarge(error) ? 'tooLarge' : 'invalid';
  }
}

/** zlib's maxOutputLength failure: a RangeError with code ERR_BUFFER_TOO_LARGE. */
function isOutputTooLarge(error: unknown): boolean {
  return (
    error instanceof RangeError && (error as { code?: unknown }).code === 'ERR_BUFFER_TOO_LARGE'
  );
}
