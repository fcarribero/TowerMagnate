import { access, mkdir, readFile, rename, rm, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import type { FetchLike } from './elevenlabs';

const ENDPOINT = 'https://api.elevenlabs.io/v1/music';
const OUTPUT_FORMAT = 'mp3_44100_128';
const MODEL_ID = 'music_v1';
const MAX_ERROR_BODY = 300;
const ID_PATTERN = /^[a-z0-9]+(-[a-z0-9]+)*$/;
export const MUSIC_MANIFEST_VERSION = 1;
export const FADE_IN_SECONDS = 0.5;
export const FADE_OUT_SECONDS = 4;

export interface Track {
  id: string;
  title: string;
  /** Full prompt sent to the API. */
  prompt: string;
}

export interface MusicList {
  lengthMs: number;
  /** Integrated loudness target in LUFS. */
  loudness: number;
  tracks: Track[];
}

export interface MusicManifestTrack {
  id: string;
  title: string;
  file: string;
  durationSeconds: number;
}

export interface MusicManifest {
  version: number;
  tracks: MusicManifestTrack[];
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function requireString(data: Record<string, unknown>, key: string, where: string): string {
  const value = data[key];
  if (typeof value !== 'string' || value.trim() === '') {
    throw new Error(`${where}.${key} must be a non-empty string`);
  }
  return value.trim();
}

/**
 * A track has either its own `prompt`, or a `variation` that goes between the
 * list's `style` and `ending`.
 */
export function parseMusicList(data: unknown): MusicList {
  if (!isObject(data) || !Array.isArray(data.tracks)) {
    throw new Error('music file must be an object with a "tracks" array');
  }
  const { lengthMs, loudness } = data;
  if (typeof lengthMs !== 'number' || lengthMs < 10_000 || lengthMs > 600_000) {
    throw new Error('lengthMs must be a number from 10000 to 600000');
  }
  if (typeof loudness !== 'number' || loudness > -6 || loudness < -40) {
    throw new Error('loudness must be a number from -40 to -6 LUFS');
  }
  const style = typeof data.style === 'string' ? data.style.trim() : '';
  const ending = typeof data.ending === 'string' ? data.ending.trim() : '';
  const ids = new Set<string>();
  const tracks = data.tracks.map((entry, index): Track => {
    const where = `tracks[${index}]`;
    if (!isObject(entry)) {
      throw new Error(`${where} must be an object`);
    }
    const id = requireString(entry, 'id', where);
    if (!ID_PATTERN.test(id)) {
      throw new Error(`${where}.id "${id}" must be lowercase words joined by dashes`);
    }
    if (ids.has(id)) {
      throw new Error(`duplicate track id "${id}"`);
    }
    ids.add(id);
    const title = requireString(entry, 'title', where);
    let prompt: string;
    if (typeof entry.prompt === 'string') {
      prompt = requireString(entry, 'prompt', where);
    } else {
      const variation = requireString(entry, 'variation', where);
      prompt = [style, variation, ending].filter((part) => part !== '').join(' ');
    }
    return { id, title, prompt };
  });
  if (tracks.length === 0) {
    throw new Error('the music list has no tracks');
  }
  return { lengthMs, loudness, tracks };
}

export async function loadMusicList(path: string): Promise<MusicList> {
  return parseMusicList(JSON.parse(await readFile(path, 'utf8')));
}

export function buildMusicBody(track: Track, lengthMs: number) {
  return {
    prompt: track.prompt,
    music_length_ms: lengthMs,
    model_id: MODEL_ID,
    force_instrumental: true,
  };
}

export async function requestMusic(
  track: Track,
  lengthMs: number,
  apiKey: string,
  fetchImpl: FetchLike = fetch,
): Promise<Buffer> {
  const response = await fetchImpl(`${ENDPOINT}?output_format=${OUTPUT_FORMAT}`, {
    method: 'POST',
    headers: {
      'xi-api-key': apiKey,
      'content-type': 'application/json',
      accept: 'audio/mpeg',
    },
    body: JSON.stringify(buildMusicBody(track, lengthMs)),
  });
  if (!response.ok) {
    const detail = (await response.text()).slice(0, MAX_ERROR_BODY);
    throw new Error(`${track.id}: ElevenLabs returned ${response.status}: ${detail}`);
  }
  const audio = Buffer.from(await response.arrayBuffer());
  if (audio.length === 0) {
    throw new Error(`${track.id}: ElevenLabs returned an empty file`);
  }
  return audio;
}

/** Reads "Duration: 00:06:00.03" from ffmpeg's log. */
export function parseDuration(ffmpegLog: string): number {
  const match = /Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)/.exec(ffmpegLog);
  if (match === null) {
    throw new Error('ffmpeg did not print a duration');
  }
  return Number(match[1]) * 3600 + Number(match[2]) * 60 + Number(match[3]);
}

/** Fades the start and end so a track change never clicks, then applies the gain. */
export function musicFilter(durationSeconds: number, gain: number): string {
  const fadeStart = Math.max(0, durationSeconds - FADE_OUT_SECONDS);
  return [
    'aformat=channel_layouts=stereo',
    `afade=t=in:st=0:d=${FADE_IN_SECONDS}`,
    `afade=t=out:st=${fadeStart.toFixed(2)}:d=${FADE_OUT_SECONDS}`,
    `volume=${gain}dB`,
  ].join(',');
}

export function buildMusicManifest(
  tracks: readonly Track[],
  durations: ReadonlyMap<string, number>,
): MusicManifest {
  return {
    version: MUSIC_MANIFEST_VERSION,
    tracks: tracks
      .filter((track) => durations.has(track.id))
      .map((track) => ({
        id: track.id,
        title: track.title,
        file: `${track.id}.mp3`,
        durationSeconds: Math.round((durations.get(track.id) ?? 0) * 100) / 100,
      })),
  };
}

export interface MusicDeps {
  getApiKey(): Promise<string>;
  request(track: Track, apiKey: string): Promise<Buffer>;
  /** Normalizes `input` into `output` and returns the duration in seconds. */
  encode(input: string, output: string): Promise<number>;
  /** Duration of a file already encoded. */
  probe(file: string): Promise<number>;
  log(message: string): void;
}

export interface MusicOptions {
  list: MusicList;
  only: readonly string[];
  rawDir: string;
  outDir: string;
  concurrency: number;
}

async function exists(path: string): Promise<boolean> {
  try {
    await access(path);
    return true;
  } catch {
    return false;
  }
}

/**
 * Calls the API only for tracks with no raw file, encodes tracks with no output,
 * and rewrites the manifest from every track that has an output.
 */
export async function generateMusic(
  options: MusicOptions,
  deps: MusicDeps,
): Promise<{ failed: string[] }> {
  await mkdir(options.rawDir, { recursive: true });
  await mkdir(options.outDir, { recursive: true });
  const wanted = options.list.tracks.filter(
    (track) => options.only.length === 0 || options.only.includes(track.id),
  );
  const failed: string[] = [];
  let apiKey: string | undefined;
  const queue = [...wanted];

  const work = async (): Promise<void> => {
    for (let track = queue.shift(); track !== undefined; track = queue.shift()) {
      const raw = join(options.rawDir, `${track.id}.mp3`);
      const out = join(options.outDir, `${track.id}.mp3`);
      try {
        if (await exists(out)) {
          continue;
        }
        if (!(await exists(raw))) {
          apiKey ??= await deps.getApiKey();
          deps.log(`${track.id}: generating "${track.title}"`);
          const audio = await deps.request(track, apiKey);
          await writeFile(`${raw}.partial`, audio);
          await rename(`${raw}.partial`, raw);
        }
        const partial = `${out}.partial.mp3`;
        try {
          const seconds = await deps.encode(raw, partial);
          await rename(partial, out);
          deps.log(`${track.id}: encoded, ${seconds.toFixed(1)} s`);
        } finally {
          await rm(partial, { force: true });
        }
      } catch (error) {
        failed.push(track.id);
        deps.log(`${track.id}: failed: ${error instanceof Error ? error.message : String(error)}`);
      }
    }
  };
  await Promise.all(Array.from({ length: Math.max(1, options.concurrency) }, work));

  const durations = new Map<string, number>();
  for (const track of options.list.tracks) {
    const out = join(options.outDir, `${track.id}.mp3`);
    if (await exists(out)) {
      durations.set(track.id, await deps.probe(out));
    }
  }
  const manifest = buildMusicManifest(options.list.tracks, durations);
  await writeFile(join(options.outDir, 'manifest.json'), `${JSON.stringify(manifest, null, 2)}\n`);
  return { failed };
}
