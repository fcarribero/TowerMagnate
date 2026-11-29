export const GAME_SPEEDS = [1, 2, 5, 10, 20] as const;

const STORAGE_KEY = 'tm.speed';
/** Where the speed was kept when only developers had it. */
const OLD_STORAGE_KEY = 'tm.developer';

/** The speed that Shift and the key 1 to 5 pick (by key code, so any layout works), or null. */
export function speedForKeyCode(code: string): number | null {
  const match = /^(?:Digit|Numpad)([1-5])$/.exec(code);
  return match ? (GAME_SPEEDS[Number(match[1]) - 1] ?? null) : null;
}

function knownSpeed(value: unknown): number | null {
  return GAME_SPEEDS.find((candidate) => candidate === value) ?? null;
}

/** The speed the player picked last in this browser, 1 when there is none. */
export function loadSpeed(): number {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (raw !== null) {
      return knownSpeed(Number(raw)) ?? 1;
    }
    const old = window.localStorage.getItem(OLD_STORAGE_KEY);
    if (old !== null) {
      return knownSpeed((JSON.parse(old) as { speed?: unknown }).speed) ?? 1;
    }
  } catch {
    // Storage is blocked or holds something else: start at 1.
  }
  return 1;
}

export function saveSpeed(speed: number): void {
  try {
    window.localStorage.setItem(STORAGE_KEY, String(speed));
  } catch {
    // The speed just is not remembered.
  }
}
