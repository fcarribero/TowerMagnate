import type { EngineEvent } from '@tower-magnate/shared';

/**
 * Notices of the meta progress systems (milestones, contracts, awards, requests, visits, loans and
 * the morning report). Tests of older systems leave them out so they keep checking their own news.
 */
const PROGRESS_NEWS =
  /^news\.(milestone|contract|awards|request|story|loan|morningReport|report)[A-Z]/;

export function isProgressNews(key: string): boolean {
  return PROGRESS_NEWS.test(key) || key === 'news.morningReport';
}

/** The events without the meta progress notices. */
export function withoutProgressNews<E extends EngineEvent>(events: readonly E[]): E[] {
  return events.filter((event) => event.type !== 'news' || !isProgressNews(event.key));
}
