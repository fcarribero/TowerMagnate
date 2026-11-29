import { STEPS_PER_HOUR } from '@tower-magnate/engine/calendar';
import type { PersonKind } from '@tower-magnate/shared';
import { t, type StringKey } from '../strings';

const STEPS_PER_DAY = 24 * STEPS_PER_HOUR;

/** Hobbies, towns and jobs a biography draws from; each list is indexed by a hash of the person. */
const HOBBY_COUNT = 12;
const TOWN_COUNT = 12;
const JOB_COUNT = 10;

/** A 32-bit hash of a string and a salt, so each fact of a person is stable and independent. */
function hashOf(text: string, salt: number): number {
  let hash = 0x811c9dc5 ^ salt;
  for (let index = 0; index < text.length; index++) {
    hash = Math.imul(hash ^ text.charCodeAt(index), 0x01000193);
  }
  return hash >>> 0;
}

/** The person's biography as sentences, drawn from their id so it never changes. */
export interface PersonBio {
  lines: string[];
}

export interface BioFacts {
  id: string;
  kind: PersonKind;
  /** When the person's stay in the tower started; null when unknown. */
  sinceStep: number | null;
  /** Trips the person finished since today's 00:00. */
  tripsToday: number;
  step: number;
}

function stayText(sinceStep: number | null, step: number): string | null {
  if (sinceStep === null) return null;
  const days = Math.floor((step - sinceStep) / STEPS_PER_DAY);
  if (days < 1) return t('window.person.bio.sinceToday');
  if (days < 365)
    return days === 1
      ? t('window.person.bio.sinceDay')
      : t('window.person.bio.sinceDays', { n: days });
  const years = Math.floor(days / 365);
  return years === 1
    ? t('window.person.bio.sinceYear')
    : t('window.person.bio.sinceYears', { n: years });
}

/**
 * A short biography: age and hometown, a hobby, what the person does for a living when they work
 * in the tower, how long they have been here and the trips they made today.
 */
export function personBio(facts: BioFacts): PersonBio {
  const age = 18 + (hashOf(facts.id, 1) % 60);
  const town = t(`window.person.bio.town.${hashOf(facts.id, 2) % TOWN_COUNT}` as StringKey);
  const hobby = t(`window.person.bio.hobby.${hashOf(facts.id, 3) % HOBBY_COUNT}` as StringKey);
  const lines = [
    t('window.person.bio.origin', { age, town }),
    t('window.person.bio.likes', { hobby }),
  ];
  if (facts.kind === 'officeWorker') {
    lines.push(
      t('window.person.bio.job', {
        job: t(`window.person.bio.job.${hashOf(facts.id, 4) % JOB_COUNT}` as StringKey),
      }),
    );
  }
  const stay = stayText(facts.sinceStep, facts.step);
  if (stay !== null) lines.push(stay);
  lines.push(
    facts.tripsToday === 1
      ? t('window.person.bio.tripToday')
      : t('window.person.bio.tripsToday', { n: facts.tripsToday }),
  );
  return { lines };
}
