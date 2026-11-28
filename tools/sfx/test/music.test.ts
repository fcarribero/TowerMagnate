import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { access } from 'node:fs/promises';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, it } from 'vitest';
import {
  buildMusicBody,
  buildMusicManifest,
  loadMusicList,
  musicFilter,
  parseDuration,
  parseMusicList,
} from '../src/music';

const packageDir = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const musicDir = resolve(packageDir, '..', '..', 'assets', 'music');

describe('music list', () => {
  it('builds prompts from the style, the variation and the ending', () => {
    const list = parseMusicList({
      lengthMs: 60_000,
      loudness: -20,
      style: 'Jazz funk.',
      ending: 'Fade out.',
      tracks: [
        { id: 'a', title: 'A', variation: 'Slow.' },
        { id: 'b', title: 'B', prompt: 'Own prompt.' },
      ],
    });
    assert.equal(list.tracks[0]?.prompt, 'Jazz funk. Slow. Fade out.');
    assert.equal(list.tracks[1]?.prompt, 'Own prompt.');
  });

  it('rejects duplicate ids, bad ids and missing text', () => {
    const base = { lengthMs: 60_000, loudness: -20 };
    assert.throws(() =>
      parseMusicList({
        ...base,
        tracks: [
          { id: 'a', title: 'A', prompt: 'x' },
          { id: 'a', title: 'A', prompt: 'x' },
        ],
      }),
    );
    assert.throws(() =>
      parseMusicList({ ...base, tracks: [{ id: 'A b', title: 'A', prompt: 'x' }] }),
    );
    assert.throws(() => parseMusicList({ ...base, tracks: [{ id: 'a', title: 'A' }] }));
    assert.throws(() => parseMusicList({ ...base, tracks: [] }));
  });

  it('asks the API for instrumental music of the list length', () => {
    const body = buildMusicBody({ id: 'a', title: 'A', prompt: 'p' }, 360_000);
    assert.deepEqual(body, {
      prompt: 'p',
      music_length_ms: 360_000,
      model_id: 'music_v1',
      force_instrumental: true,
    });
  });

  it('the committed list has 12 tracks of six minutes', async () => {
    const list = await loadMusicList(join(packageDir, 'music.json'));
    assert.equal(list.tracks.length, 12);
    assert.equal(list.lengthMs, 360_000);
  });
});

describe('music encoding', () => {
  it('reads the duration from the ffmpeg log', () => {
    assert.equal(parseDuration('  Duration: 00:06:00.05, start: 0.0'), 360.05);
    assert.throws(() => parseDuration('nothing'));
  });

  it('fades both ends and applies the gain', () => {
    assert.equal(
      musicFilter(360, -3.5),
      'aformat=channel_layouts=stereo,afade=t=in:st=0:d=0.5,afade=t=out:st=356.00:d=4,volume=-3.5dB',
    );
  });

  it('lists only the tracks that were encoded, in list order', () => {
    const manifest = buildMusicManifest(
      [
        { id: 'a', title: 'A', prompt: 'x' },
        { id: 'b', title: 'B', prompt: 'x' },
      ],
      new Map([['b', 300.123]]),
    );
    assert.deepEqual(manifest, {
      version: 1,
      tracks: [{ id: 'b', title: 'B', file: 'b.mp3', durationSeconds: 300.12 }],
    });
  });

  it('every track in the committed manifest has its file', async () => {
    const manifest = JSON.parse(await readFile(join(musicDir, 'manifest.json'), 'utf8')) as {
      tracks: { file: string }[];
    };
    for (const track of manifest.tracks) {
      await access(join(musicDir, track.file));
    }
  });
});
