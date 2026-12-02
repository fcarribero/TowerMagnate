/**
 * Writes the saved states the C# engine must load and save unchanged. Each state is the text of
 * `serializeState` with `schemaVersion` set to 1, and `state-hashes.json` holds its `hashState`.
 * Run with `pnpm exec tsx scripts/engine-cs/state-fixtures.ts`.
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import type { Fire, TowerState } from '../../packages/shared/src/engine';
import { STEPS_PER_HOUR } from '../../packages/engine/src/calendar';
import { STEPS_PER_DAY } from '../../packages/engine/src/clock';
import { openFire } from '../../packages/engine/src/events/decisions';
import { noDamage } from '../../packages/engine/src/events/fire-cells';
import { igniteLevel } from '../../packages/engine/src/events/fire';
import { hashState } from '../../packages/engine/src/hash';
import { serializeState } from '../../packages/engine/src/serialization';
import { step } from '../../packages/engine/src/step';
import { stepAcceptingStars } from '../../packages/engine/src/testing/accept-stars';
import { eventShowcaseTower } from '../../packages/engine/src/testing/event-showcase-tower';
import { hundredFloorTower } from '../../packages/engine/src/testing/hundred-floor-tower';
import { runScenario } from '../../packages/engine/src/testing/scenario';
import { tenFloorOfficeTowerPlan } from '../../packages/engine/src/testing/ten-floor-office-tower';
import { buildTower } from '../../packages/engine/src/testing/tower-builder';
import {
  createVerticalSliceEngine,
  verticalSliceTower,
} from '../../packages/engine/src/testing/vertical-slice';

const here = dirname(fileURLToPath(import.meta.url));
const outDir = resolve(here, '../../packages/engine-cs/fixtures/states');

function tenFloorOffice(): TowerState {
  return runScenario({ tower: buildTower(tenFloorOfficeTowerPlan()).state, days: 2 }).state;
}

function verticalSlice(): TowerState {
  const engine = createVerticalSliceEngine();
  let state = verticalSliceTower();
  for (let day = 0; day < 3; day++) {
    state = stepAcceptingStars(engine.step, state, [], STEPS_PER_DAY).state;
  }
  return state;
}

function hundredFloor(): TowerState {
  return runScenario({ tower: hundredFloorTower(), days: 1 }).state;
}

/** The showcase tower with a fire lit on level 40 at 15:00 of day 2, then run for two hours. */
function eventShowcase(): TowerState {
  const state = eventShowcaseTower();
  state.step = 2 * STEPS_PER_DAY + 15 * STEPS_PER_HOUR;
  const context = { state, events: [] };
  const fire = openFire(context, 40) as Fire;
  igniteLevel(context, fire, 40, 150, noDamage());
  const after = stepAcceptingStars(step, state, [], 2 * STEPS_PER_HOUR).state;
  if (after.activeEvents.length === 0) throw new Error('The fire ended before the save');
  return after;
}

const fixtures: Record<string, () => TowerState> = {
  'state-ten-floor-office': tenFloorOffice,
  'state-vertical-slice': verticalSlice,
  'state-hundred-floor': hundredFloor,
  'state-event-showcase': eventShowcase,
};

mkdirSync(outDir, { recursive: true });
const hashes: Record<string, string> = {};
for (const [name, build] of Object.entries(fixtures)) {
  const state = build();
  state.schemaVersion = 1;
  const text = serializeState(state);
  const hash = hashState(state);
  if (hashState(JSON.parse(text)) !== hash) {
    throw new Error(`${name}: the live state and its saved text hash differently`);
  }
  writeFileSync(resolve(outDir, `${name}.json`), text);
  hashes[name] = hash;
  console.log(`${name}: ${text.length} chars, hash ${hash}`);
}
writeFileSync(resolve(outDir, 'state-hashes.json'), `${JSON.stringify(hashes, null, 2)}\n`);
