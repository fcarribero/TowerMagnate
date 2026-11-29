export interface DeveloperSettings {
  infiniteMoney: boolean;
}

const STORAGE_KEY = 'tm.developer';
const DEFAULTS: DeveloperSettings = { infiniteMoney: false };

export function load(): DeveloperSettings {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (raw === null) {
      return DEFAULTS;
    }
    const parsed = JSON.parse(raw) as Partial<DeveloperSettings>;
    return { infiniteMoney: parsed.infiniteMoney === true };
  } catch {
    return DEFAULTS;
  }
}

export function save(settings: DeveloperSettings): void {
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
  } catch {
    // The settings just are not remembered.
  }
}
