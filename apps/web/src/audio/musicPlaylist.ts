export type RandomSource = () => number;

/** Fisher-Yates shuffle of 0..count-1. */
export function shuffledOrder(count: number, random: RandomSource): number[] {
  const order = Array.from({ length: count }, (_, index) => index);
  for (let i = count - 1; i > 0; i -= 1) {
    const j = Math.floor(random() * (i + 1));
    [order[i], order[j]] = [order[j] as number, order[i] as number];
  }
  return order;
}

/**
 * Plays every track once in a random order, then shuffles again. A new round never
 * starts with the track that ended the last one, so no track plays twice in a row.
 */
export class Playlist {
  private order: number[];
  private position = 0;

  constructor(
    private readonly count: number,
    private readonly random: RandomSource = Math.random,
  ) {
    this.order = shuffledOrder(count, random);
  }

  /** Index of the current track, or null with no tracks. */
  get current(): number | null {
    return this.count === 0 ? null : (this.order[this.position] ?? null);
  }

  next(): number | null {
    if (this.count === 0) {
      return null;
    }
    if (this.position + 1 < this.order.length) {
      this.position += 1;
      return this.current;
    }
    const last = this.current;
    const order = shuffledOrder(this.count, this.random);
    if (this.count > 1 && order[0] === last) {
      [order[0], order[1]] = [order[1] as number, order[0] as number];
    }
    this.order = order;
    this.position = 0;
    return this.current;
  }

  /** Goes back one track in this round; on the first track it stays there. */
  previous(): number | null {
    if (this.position > 0) {
      this.position -= 1;
    }
    return this.current;
  }
}
