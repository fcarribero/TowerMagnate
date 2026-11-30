import { describe, expect, it } from 'vitest';
import { planStructureRow } from './structurePlan';
import { coveredRows } from './unitCover';

const WIDTH = 375;
const row = (from: number, to: number, cell: string): string =>
  '.'.repeat(from) + cell.repeat(to - from + 1) + '.'.repeat(WIDTH - to - 1);

describe('coveredRows', () => {
  it('marks the cells under a placed unit on its level', () => {
    const covered = coveredRows([{ type: 'office', x: 10, level: 5 }]);
    expect(covered.get(5)?.slice(9, 20)).toBe('.' + 'u'.repeat(9) + '.');
  });

  it('marks the cells under a rooftop unit as open air', () => {
    const covered = coveredRows([{ type: 'viewpoint', x: 10, level: 5 }]);
    expect(covered.get(5)?.slice(9, 21)).toBe('.' + 'o'.repeat(10) + '.');
  });

  it('leaves construction sites uncovered so the floor stays under them', () => {
    expect(coveredRows([{ type: 'office', x: 10, level: 5, construction: 40 }]).size).toBe(0);
  });

  it('ignores stairs-like transports and structure', () => {
    expect(coveredRows([{ type: 'floor', x: 10, level: 5 }]).size).toBe(0);
  });
});

describe('floor under units', () => {
  it('draws no floor sprite under a unit but keeps the rest of the run', () => {
    const source = {
      row: (level: number) => (level === 5 ? row(10, 29, 'f') : undefined),
      mainLobbyHeight: null,
      covered: () => row(15, 19, 'u'),
    };
    const floors = planStructureRow(5, source).filter((piece) => piece.subject === 'floor');
    expect(floors.map((piece) => [piece.x, piece.width])).toEqual([
      [80, 40],
      [160, 80],
    ]);
  });

  it('draws no walls, roof or roof props over a rooftop unit', () => {
    // A floor run 10..39 on level 5 with a viewpoint on 30..39 at its right end.
    const source = {
      row: (level: number) => (level === 5 ? row(10, 39, 'f') : undefined),
      mainLobbyHeight: null,
      covered: () => row(30, 39, 'o'),
    };
    const pieces = planStructureRow(5, source);
    const right = pieces.find((piece) => piece.subject === 'edge-right');
    expect(right?.x).toBe(30 * 8);
    for (const piece of pieces) {
      expect(piece.x, piece.subject).toBeLessThan(30 * 8 + 3);
    }
  });
});
