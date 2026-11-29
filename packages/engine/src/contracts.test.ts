import { CONTRACTS_ACTIVE, type EngineEvent, type TowerState } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { STEPS_PER_DAY } from './clock';
import { contractProgress, contractsHook, contractSystem, drawContract } from './contracts';
import { reputationOf } from './reputation';
import { createTower } from './state';
import { newUnit } from './units';

function runMidnight(state: TowerState, day: number): EngineEvent[] {
  state.step = day * STEPS_PER_DAY;
  const context = { state, events: [] as EngineEvent[] };
  contractsHook.run(context, { step: state.step, dayNumber: day, weekday: 0 });
  return context.events;
}

function runHour(state: TowerState): EngineEvent[] {
  state.step = Math.ceil((state.step + 1) / 360) * 360;
  const context = { state, events: [] as EngineEvent[] };
  contractSystem(context);
  return context.events;
}

function newsKeys(events: readonly EngineEvent[]): string[] {
  return events.flatMap((event) => (event.type === 'news' ? [event.key] : []));
}

describe('city contracts', () => {
  it('fill the open places at 00:00 with different goals and the same draw for the same day', () => {
    const state = createTower(1);
    const events = runMidnight(state, 1);
    const contracts = state.progress?.contracts ?? [];
    expect(contracts).toHaveLength(CONTRACTS_ACTIVE);
    expect(new Set(contracts.map((c) => `${c.kind}:${c.unitType ?? ''}`)).size).toBe(
      CONTRACTS_ACTIVE,
    );
    expect(contracts.every((c) => c.deadlineStep === 8 * STEPS_PER_DAY)).toBe(true);
    expect(newsKeys(events)).toEqual(['news.contractNew']);

    const again = createTower(1);
    runMidnight(again, 1);
    expect(again.progress?.contracts).toEqual(contracts);
  });

  it('pay the reward and raise the reputation once the target is met', () => {
    const state = createTower(1);
    state.progress = {
      milestones: {},
      contracts: [
        {
          id: 1,
          kind: 'units',
          unitType: 'office',
          target: 2,
          reward: 60_000,
          segment: 'business',
          deadlineStep: 10 * STEPS_PER_DAY,
        },
      ],
    };
    const contract = state.progress.contracts?.[0];
    if (contract === undefined) throw new Error('no contract');
    state.units.u1 = newUnit('u1', 'office', 10, 2);
    expect(contractProgress(state, contract)).toBe(1);
    expect(runHour(state)).toEqual([]);

    state.units.u2 = newUnit('u2', 'office', 20, 2);
    const money = state.money;
    const events = runHour(state);
    expect(state.money).toBe(money + 60_000);
    expect(state.progress.contracts).toEqual([]);
    expect(state.progress.contractsDone).toBe(1);
    expect(reputationOf(state, 'business')).toBe(54);
    expect(newsKeys(events)).toEqual(['news.contractDone']);
  });

  it('end unmet at the deadline and say so', () => {
    const state = createTower(1);
    runMidnight(state, 1);
    const events = runMidnight(state, 8);
    expect(newsKeys(events)).toContain('news.contractFailed');
    expect(state.progress?.contracts?.every((c) => c.deadlineStep > state.step)).toBe(true);
  });

  it('ask for more than the tower has', () => {
    const state = createTower(1);
    state.units.u1 = newUnit('u1', 'office', 10, 2);
    for (let id = 1; id < 20; id++) {
      const contract = drawContract(state, id, 3);
      if (contract !== null)
        expect(contractProgress(state, contract)).toBeLessThan(contract.target);
    }
  });
});
