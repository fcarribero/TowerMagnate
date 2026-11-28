/** Written by `pnpm music` in `tools/sfx` to `assets/music`, which Vite serves from the site root. */
export interface MusicTrack {
  id: string;
  title: string;
  /** Relative to the manifest. */
  file: string;
  durationSeconds: number;
}

export function musicBaseUrl(baseUrl = import.meta.env.BASE_URL): string {
  return `${baseUrl}music/`;
}

export function musicManifestUrl(baseUrl = import.meta.env.BASE_URL): string {
  return `${musicBaseUrl(baseUrl)}manifest.json`;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

/** Skips entries it cannot read instead of failing the whole list. */
export function parseMusicManifest(data: unknown): MusicTrack[] {
  if (!isRecord(data) || !Array.isArray(data.tracks)) {
    throw new Error('music manifest has no "tracks" array');
  }
  const tracks: MusicTrack[] = [];
  for (const entry of data.tracks) {
    if (!isRecord(entry)) {
      continue;
    }
    const { id, title, file, durationSeconds } = entry;
    if (
      typeof id === 'string' &&
      typeof title === 'string' &&
      typeof file === 'string' &&
      typeof durationSeconds === 'number' &&
      Number.isFinite(durationSeconds)
    ) {
      tracks.push({ id, title, file, durationSeconds });
    }
  }
  return tracks;
}
