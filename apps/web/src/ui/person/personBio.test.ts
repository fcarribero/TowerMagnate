import { describe, expect, it } from 'vitest';
import { personBio } from './personBio';

const DAY = 8_640;

describe('personBio', () => {
  it('draws the same facts for the same person every time', () => {
    const facts = {
      id: 'p42',
      kind: 'resident' as const,
      sinceStep: 0,
      tripsToday: 3,
      step: DAY * 10,
    };
    expect(personBio(facts)).toEqual(personBio(facts));
    const lines = personBio(facts).lines;
    expect(lines[0]).toMatch(/^Tiene \d+ años y nació en .+\.$/);
    expect(lines[1]).toMatch(/^Le gusta .+\.$/);
    expect(lines).toContain('Lleva 10 días en la torre.');
    expect(lines).toContain('Hoy hizo 3 viajes.');
  });

  it('names a job only for office workers and counts years after a year', () => {
    const worker = personBio({
      id: 'p7',
      kind: 'officeWorker',
      sinceStep: 0,
      tripsToday: 1,
      step: DAY * 800,
    });
    expect(worker.lines.some((line) => line.startsWith('Trabaja en '))).toBe(true);
    expect(worker.lines).toContain('Lleva 2 años en la torre.');
    expect(worker.lines).toContain('Hoy hizo 1 viaje.');
    const guest = personBio({
      id: 'p8',
      kind: 'hotelGuest',
      sinceStep: null,
      tripsToday: 0,
      step: 0,
    });
    expect(guest.lines.some((line) => line.startsWith('Trabaja en '))).toBe(false);
    expect(guest.lines.some((line) => line.startsWith('Lleva'))).toBe(false);
  });
});
