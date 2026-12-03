/**
 * Writes the Unity client's Spanish string table, apps/unity/Assets/TowerMagnate/Ui/Resources/Strings/es.json,
 * from the web's SPANISH_STRINGS. Keys that only make sense in a browser are dropped and the
 * desktop keys of the UI spec ("Strings and language") are added; where both have a key, the
 * spec's text wins. Run once with `pnpm exec tsx scripts/unity/strings.ts`; after that the JSON
 * is the source and is edited by hand.
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { SPANISH_STRINGS } from '../../apps/web/src/ui/spanishStrings';

const ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const OUTPUT = resolve(ROOT, 'apps/unity/Assets/TowerMagnate/Ui/Resources/Strings/es.json');

const DROPPED_KEYS = new Set(['ui.viewportTooSmall', 'game.outdated', 'game.reload']);
const DROPPED_PREFIXES = ['ui.stage.'];

const DESKTOP_STRINGS: Record<string, string> = {
  'ui.windowTooSmall': 'Agrandá la ventana para jugar.',
  'ui.quit': 'Salir del juego',
  'ui.saving': 'Guardando...',
  'ui.windowSettings': 'Configuración',
  'status.offline': 'Sin conexión',
  'start.offline':
    'No hay conexión con el servidor. Jugás con la copia guardada en esta computadora y se sube cuando vuelva la conexión.',
  'start.conflictKept':
    'Tu copia en esta computadora no se había subido y el servidor tenía otra partida. Seguís con la del servidor; la tuya quedó guardada en {path}.',
  'start.serverWon':
    'El servidor tenía una partida más nueva y reemplazó a esta. Esta torre quedó guardada en {path}.',
  'start.stale': 'La torre se abrió en otra computadora.',
  'start.noUser':
    'No se pudo comprobar la sesión con el servidor y no hay una torre guardada en esta computadora.',
  'start.playRefused': 'El servidor no pudo abrir la torre.',
  'start.downloadFailed': 'No se pudo bajar la torre. Probá de nuevo.',
  'start.noServerNoCopy':
    'No se pudo conectar con el servidor y no hay una copia de esta torre en esta computadora.',
  'start.conflictNotKept':
    'Tu copia en esta computadora no se había subido y no se pudo apartar. La torre no se abrió para no perderla.',
  'start.failed': 'No se pudo empezar la partida.',
  'start.code': 'Código: {code}',
  'auth.noServer': 'No hay un servidor configurado.',
  'dialog.newTowerFailed.title': 'Torre nueva',
  'dialog.newTowerFailed.body': 'No se pudo empezar una torre nueva. Seguís con la que tenías.',
  'settings.display': 'Pantalla',
  'settings.window': 'Ventana',
  'settings.fullscreen': 'Pantalla completa',
  'settings.borderless': 'Ventana sin bordes',
  'settings.resolution': 'Resolución',
  'settings.vsync': 'Sincronización vertical',
  'settings.uiSize': 'Tamaño de la interfaz',
  'settings.newsMotion': 'Animar las noticias',
  'settings.yes': 'Sí',
  'settings.no': 'No',
};

function isDropped(key: string): boolean {
  return DROPPED_KEYS.has(key) || DROPPED_PREFIXES.some((prefix) => key.startsWith(prefix));
}

const merged: Record<string, string> = {};
for (const [key, text] of Object.entries(SPANISH_STRINGS)) {
  if (!isDropped(key)) {
    merged[key] = text;
  }
}
Object.assign(merged, DESKTOP_STRINGS);

const sorted: Record<string, string> = {};
for (const key of Object.keys(merged).sort()) {
  sorted[key] = merged[key] as string;
}

mkdirSync(dirname(OUTPUT), { recursive: true });
writeFileSync(OUTPUT, `${JSON.stringify(sorted, null, 2)}\n`, 'utf8');
console.log(`Wrote ${Object.keys(sorted).length} strings to ${OUTPUT}`);
