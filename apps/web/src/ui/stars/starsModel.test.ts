import { describe, expect, it } from 'vitest';
import { nextStarChecklist, populationProgress, starsView } from './starsModel';

describe('starsView', () => {
  it('points 1 star at the 2 star requirement and 300 population', () => {
    expect(starsView(1).next).toMatchObject({
      rank: 2,
      requirement: 'stars.req.2',
      targetPopulation: 300,
    });
  });

  it('points 3 stars at the 4 star requirement and 5,000 population', () => {
    expect(starsView(3).next).toMatchObject({
      rank: 4,
      requirement: 'stars.req.4',
      targetPopulation: 5000,
    });
  });

  it('points 5 stars at the Torre requirement', () => {
    expect(starsView(5).next).toMatchObject({
      titleLabel: 'window.stars.nextTower',
      requirement: 'stars.req.tower',
      targetPopulation: 15000,
    });
  });

  it('has no next step at Torre', () => {
    const view = starsView(6);
    expect(view.currentLabel).toBe('window.stars.currentTower');
    expect(view.next).toBeNull();
  });
});

describe('populationProgress', () => {
  it('is the share of the target, kept between 0 and 1', () => {
    expect(populationProgress(120, 300)).toBeCloseTo(0.4);
    expect(populationProgress(900, 300)).toBe(1);
    expect(populationProgress(-5, 300)).toBe(0);
  });
});

describe('nextStarChecklist', () => {
  const count = (n: number): string => String(n);

  it('puts the population first, capped at the target, then each requirement', () => {
    const items = nextStarChecklist(2, 1500, [{ requirement: 'security', met: false }], count);
    expect(items).toEqual([
      {
        label: 'stars.check.population',
        params: { n: '1000', target: '1000' },
        met: true,
      },
      { label: 'stars.check.security', params: {}, met: false },
    ]);
  });

  it('is empty at the Torre rank', () => {
    expect(nextStarChecklist(6, 20000, [], count)).toEqual([]);
  });
});
