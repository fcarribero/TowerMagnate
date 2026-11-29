import {
  STORY_DAYS,
  STORY_INSPECTOR_FINE_BY_STARS,
  STORY_INSPECTOR_GRANT_BY_STARS,
  STORY_INSPECTOR_MAX_POOR_PERCENT,
  STORY_INFLUENCER_VISITS,
  STORY_KINDS,
  STORY_REPUTATION_GAIN,
  STORY_REPUTATION_LOSS,
  STORY_WEEKLY_CHANCE_PERCENT,
  type NewsId,
  type Story,
  type StoryKind,
  type TowerState,
} from '@tower-magnate/shared';
import { WEEKDAYS } from './calendar';
import { STEPS_PER_DAY } from './clock';
import { keyedHash } from './couriers';
import { progressOf } from './milestones';
import { chargeMoney, creditMoney } from './money';
import { emitNews } from './news';
import { addReputation } from './reputation';
import type { ScheduledHook } from './scheduler';
import type { StepContext } from './step';
import { isHotelRoomType } from './units';

const STORY_SALT = 0x73746f72;

const ARRIVAL_NEWS: Record<StoryKind, NewsId> = {
  critic: 'news.storyCriticArrives',
  inspector: 'news.storyInspectorArrives',
  influencer: 'news.storyInfluencerArrives',
};

const RESULT_NEWS: Record<StoryKind, { good: NewsId; bad: NewsId }> = {
  critic: { good: 'news.storyCriticGood', bad: 'news.storyCriticBad' },
  inspector: { good: 'news.storyInspectorGood', bad: 'news.storyInspectorBad' },
  influencer: { good: 'news.storyInfluencerGood', bad: 'news.storyInfluencerBad' },
};

function hotelRooms(state: TowerState) {
  return Object.values(state.units).filter((unit) => isHotelRoomType(unit.type));
}

/** The food venues and shops, which keep daily customer counts. */
function venues(state: TowerState) {
  return Object.values(state.units).filter(
    (unit) =>
      unit.type === 'fast-food' || unit.type === 'restaurant' || unit.type === 'retail-shop',
  );
}

/** Whether a visitor of this kind has anything to see in the tower now. */
function canVisit(state: TowerState, kind: StoryKind): boolean {
  switch (kind) {
    case 'critic':
      return hotelRooms(state).length >= 3;
    case 'inspector':
      return state.stars >= 2;
    case 'influencer':
      return venues(state).length >= 2;
  }
}

/**
 * How the visit is going now: true when the visitor would leave pleased. The critic looks at the
 * hotel rooms' grades, the inspector at the share of units graded poor and the influencer at
 * yesterday's customers of the food venues and shops.
 */
export function storyOutlook(state: TowerState, kind: StoryKind): boolean {
  if (kind === 'critic') {
    const rooms = hotelRooms(state);
    const good = rooms.filter((room) => room.evaluation === 'good').length;
    const poor = rooms.filter((room) => room.evaluation === 'poor').length;
    return rooms.length > 0 && good >= poor && good > 0;
  }
  if (kind === 'inspector') {
    const graded = Object.values(state.units).filter((unit) => unit.evaluation !== null);
    const poor = graded.filter((unit) => unit.evaluation === 'poor').length;
    return graded.length > 0 && poor * 100 <= graded.length * STORY_INSPECTOR_MAX_POOR_PERCENT;
  }
  const list = venues(state);
  if (list.length === 0) return false;
  const visits = list.reduce((sum, unit) => sum + (unit.venue?.previousDayCount ?? 0), 0);
  return visits / list.length >= STORY_INFLUENCER_VISITS;
}

function finish(context: StepContext, story: Story): void {
  const { state } = context;
  const pleased = storyOutlook(state, story.kind);
  const news = RESULT_NEWS[story.kind];
  let amount: number | undefined;
  if (story.kind === 'inspector') {
    if (pleased) {
      amount = creditMoney(state, 'events', STORY_INSPECTOR_GRANT_BY_STARS[state.stars] ?? 0);
    } else {
      amount = STORY_INSPECTOR_FINE_BY_STARS[state.stars] ?? 0;
      chargeMoney(state, 'events', amount);
    }
  } else {
    const segment = story.kind === 'critic' ? 'hotel' : 'business';
    addReputation(state, segment, pleased ? STORY_REPUTATION_GAIN : -STORY_REPUTATION_LOSS);
  }
  const progress = progressOf(state);
  delete progress.story;
  progress.storiesDone = (progress.storiesDone ?? 0) + 1;
  context.events.push(
    ...emitNews(
      state,
      pleased ? news.good : news.bad,
      amount === undefined ? {} : { params: { amount } },
    ),
  );
}

/**
 * Every Monday at 09:00 a visitor may come for STORY_DAYS days: a hotel critic, a city inspector
 * or an influencer, among those with something to see. The pick is a hash of the week, never the
 * simulation's random stream. While the visit lasts, each 09:00 posts how it is going.
 */
export const storyArrivalHook: ScheduledHook = {
  name: 'story-arrival',
  schedule: { every: 'week', weekday: WEEKDAYS.monday, hour: 9, minute: 0 },
  run(context, occurrence) {
    const { state } = context;
    if (state.progress?.story !== undefined) return;
    const week = Math.floor(occurrence.dayNumber / 7);
    const roll = keyedHash(STORY_SALT, week);
    if (roll % 100 >= STORY_WEEKLY_CHANCE_PERCENT) return;
    const kinds = STORY_KINDS.filter((kind) => canVisit(state, kind));
    if (kinds.length === 0) return;
    const kind = kinds[(roll >>> 8) % kinds.length] as StoryKind;
    progressOf(state).story = {
      kind,
      startStep: state.step,
      endStep: state.step + STORY_DAYS * STEPS_PER_DAY,
    };
    context.events.push(...emitNews(state, ARRIVAL_NEWS[kind], { params: { n: STORY_DAYS } }));
  },
};

/** Every day at 09:00 a visit under way says how it is going, or ends on its last day. */
export const storyDailyHook: ScheduledHook = {
  name: 'story-daily',
  schedule: { every: 'day', hour: 9, minute: 0 },
  run(context) {
    const { state } = context;
    const story = state.progress?.story;
    if (story === undefined || story.startStep === state.step) return;
    if (state.step >= story.endStep) {
      finish(context, story);
      return;
    }
    const pleased = storyOutlook(state, story.kind);
    context.events.push(
      ...emitNews(state, pleased ? 'news.storyGoingWell' : 'news.storyGoingBadly'),
    );
  },
};
