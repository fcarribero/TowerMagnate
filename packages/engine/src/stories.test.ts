import type { EngineEvent, Story, TowerState } from '@tower-magnate/shared';
import { describe, expect, it } from 'vitest';
import { STEPS_PER_HOUR } from './calendar';
import { STEPS_PER_DAY } from './clock';
import { reputationOf } from './reputation';
import { storyArrivalHook, storyDailyHook, storyOutlook } from './stories';
import { createTower } from './state';
import { newUnit } from './units';

const NINE = 9 * STEPS_PER_HOUR;

function runDaily(state: TowerState, day: number): EngineEvent[] {
  state.step = day * STEPS_PER_DAY + NINE;
  const context = { state, events: [] as EngineEvent[] };
  storyDailyHook.run(context, { step: state.step, dayNumber: day, weekday: 0 });
  return context.events;
}

function newsKeys(events: readonly EngineEvent[]): string[] {
  return events.flatMap((event) => (event.type === 'news' ? [event.key] : []));
}

function withStory(state: TowerState, story: Story): void {
  state.progress = { milestones: {}, story };
}

function hotelWith(grades: ('good' | 'fair' | 'poor')[]): TowerState {
  const state = createTower(1);
  grades.forEach((grade, index) => {
    const room = newUnit(`u${index + 1}`, 'single-room', index * 10, 2);
    room.evaluation = grade;
    state.units[room.id] = room;
  });
  return state;
}

describe('visits', () => {
  it('a critic is pleased with more good rooms than poor ones', () => {
    expect(storyOutlook(hotelWith(['good', 'poor', 'fair']), 'critic')).toBe(true);
    expect(storyOutlook(hotelWith(['good', 'poor', 'poor']), 'critic')).toBe(false);
  });

  it('report how the visit goes each day and give the verdict on the last day', () => {
    const state = hotelWith(['good', 'good', 'fair']);
    withStory(state, { kind: 'critic', startStep: NINE, endStep: 3 * STEPS_PER_DAY + NINE });
    expect(newsKeys(runDaily(state, 1))).toEqual(['news.storyGoingWell']);
    expect(newsKeys(runDaily(state, 3))).toEqual(['news.storyCriticGood']);
    expect(reputationOf(state, 'hotel')).toBe(60);
    expect(state.progress?.story).toBeUndefined();
    expect(state.progress?.storiesDone).toBe(1);
  });

  it('an inspector fines a tower with many poor grades', () => {
    const state = hotelWith(['poor', 'poor', 'good']);
    state.stars = 2;
    withStory(state, { kind: 'inspector', startStep: NINE, endStep: 3 * STEPS_PER_DAY + NINE });
    const money = state.money;
    expect(newsKeys(runDaily(state, 3))).toEqual(['news.storyInspectorBad']);
    expect(state.money).toBe(money - 50_000);
  });

  it('nobody comes to a tower with nothing to see', () => {
    const state = createTower(1);
    for (let week = 0; week < 10; week++) {
      state.step = week * 7 * STEPS_PER_DAY + NINE;
      const context = { state, events: [] as EngineEvent[] };
      storyArrivalHook.run(context, { step: state.step, dayNumber: week * 7, weekday: 0 });
      expect(context.events).toEqual([]);
    }
    expect(state.progress?.story).toBeUndefined();
  });

  it('a visitor comes in some of the weeks once there is something to see', () => {
    const state = hotelWith(['good', 'good', 'good']);
    let visits = 0;
    for (let week = 0; week < 20; week++) {
      state.progress = { milestones: {} };
      state.step = week * 7 * STEPS_PER_DAY + NINE;
      const context = { state, events: [] as EngineEvent[] };
      storyArrivalHook.run(context, { step: state.step, dayNumber: week * 7, weekday: 0 });
      if (state.progress.story !== undefined) visits += 1;
    }
    expect(visits).toBeGreaterThan(3);
    expect(visits).toBeLessThan(17);
  });
});
