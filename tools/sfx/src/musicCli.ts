import { homedir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';
import { findApiKey } from './apiKey';
import {
  TRUE_PEAK_CEILING,
  assertFfmpegAvailable,
  ffmpegBinary,
  measureLoudness,
  runFfmpeg,
} from './audio';
import { generateMusic, loadMusicList, musicFilter, parseDuration, requestMusic } from './music';

const packageDir = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const repoRoot = resolve(packageDir, '..', '..');

const usage = `Usage: pnpm music [options]

  --only <ids>         comma-separated track ids (default: all)
  --concurrency <n>    tracks generated at the same time (default: 2, the ElevenLabs plan limit)
  --help               show this help`;

async function probe(ffmpeg: string, file: string): Promise<number> {
  // ffmpeg with no output exits with an error but still prints the duration.
  try {
    await runFfmpeg(ffmpeg, ['-hide_banner', '-i', file]);
  } catch (error) {
    return parseDuration(String(error));
  }
  throw new Error(`could not read the duration of ${file}`);
}

async function encode(ffmpeg: string, loudness: number, input: string, output: string) {
  const seconds = await probe(ffmpeg, input);
  const measured = await measureLoudness(ffmpeg, input);
  const gain =
    Math.round(
      Math.min(loudness - measured.integrated, TRUE_PEAK_CEILING - measured.truePeak) * 100,
    ) / 100;
  await runFfmpeg(ffmpeg, [
    '-y',
    '-hide_banner',
    '-loglevel',
    'error',
    '-i',
    input,
    '-af',
    musicFilter(seconds, gain),
    '-ar',
    '44100',
    '-ac',
    '2',
    '-map_metadata',
    '-1',
    '-c:a',
    'libmp3lame',
    '-b:a',
    '128k',
    '-f',
    'mp3',
    output,
  ]);
  return seconds;
}

async function main(): Promise<void> {
  const { values } = parseArgs({
    options: {
      only: { type: 'string', default: '' },
      concurrency: { type: 'string', default: '2' },
      help: { type: 'boolean', default: false },
    },
  });
  if (values.help) {
    console.log(usage);
    return;
  }
  const list = await loadMusicList(join(packageDir, 'music.json'));
  const ffmpeg = ffmpegBinary();
  await assertFfmpegAvailable(ffmpeg);
  const envFiles = [
    join(packageDir, '.env'),
    join(repoRoot, '.env'),
    join(homedir(), '.claude', 'elevenlabs.env'),
  ];
  const { failed } = await generateMusic(
    {
      list,
      only: values.only
        .split(',')
        .map((id) => id.trim())
        .filter((id) => id !== ''),
      rawDir: join(packageDir, 'music-raw'),
      outDir: join(repoRoot, 'assets', 'music'),
      concurrency: Number(values.concurrency) || 1,
    },
    {
      getApiKey: () => findApiKey(process.env, envFiles),
      request: (track, apiKey) => requestMusic(track, list.lengthMs, apiKey),
      encode: (input, output) => encode(ffmpeg, list.loudness, input, output),
      probe: (file) => probe(ffmpeg, file),
      log: (message) => console.log(message),
    },
  );
  if (failed.length > 0) {
    console.error(`Failed: ${failed.join(', ')}`);
    process.exitCode = 1;
  }
}

main().catch((error: unknown) => {
  console.error(error instanceof Error ? error.message : error);
  process.exitCode = 1;
});
