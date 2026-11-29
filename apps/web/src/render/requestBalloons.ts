import { Container, Graphics } from 'pixi.js';
import type { ClientStore } from '../model/clientStore';
import type { WorldRect } from './camera';

const BALLOON_FILL = 0xffffff;
const BALLOON_EDGE = 0x1b1b2a;
const MARK_COLOR = 0xe0452b;
/** Gap between the top of the head and the tail of the balloon. */
const GAP = 3;

/**
 * Speech balloons with an exclamation mark over the people who asked the tower for something.
 * Each frame the balloons follow their person; someone off screen or not drawn shows none.
 */
export class RequestBalloons {
  readonly view = new Container();
  private readonly balloons = new Map<string, Graphics>();

  /** The people who carry a balloon now; balloons of anyone else are removed. */
  setPeople(ids: readonly string[]): void {
    const keep = new Set(ids);
    for (const [id, balloon] of this.balloons) {
      if (!keep.has(id)) {
        balloon.destroy();
        this.balloons.delete(id);
      }
    }
    for (const id of keep) {
      if (this.balloons.has(id)) continue;
      const balloon = drawBalloon(new Graphics());
      balloon.visible = false;
      this.view.addChild(balloon);
      this.balloons.set(id, balloon);
    }
  }

  /** Puts each balloon over its person's rectangle, or hides it when the person is not drawn. */
  place(rectOf: (id: string) => WorldRect | undefined): void {
    for (const [id, balloon] of this.balloons) {
      const rect = rectOf(id);
      balloon.visible = rect !== undefined;
      if (rect !== undefined) {
        balloon.position.set(Math.round(rect.x + rect.width / 2), Math.round(rect.y - GAP));
      }
    }
  }
}

/** A 9 x 8 balloon with its tail at (0, 0) and a red "!" inside. */
function drawBalloon(balloon: Graphics): Graphics {
  return balloon
    .rect(-5, -11, 11, 8)
    .fill(BALLOON_EDGE)
    .rect(-4, -10, 9, 6)
    .fill(BALLOON_FILL)
    .poly([-1, -3, 2, -3, 0, 0])
    .fill(BALLOON_EDGE)
    .rect(0, -9, 1, 3)
    .fill(MARK_COLOR)
    .rect(0, -5, 1, 1)
    .fill(MARK_COLOR);
}

/** Calls `show` with the people who asked for something, whenever the list changes. */
export function bindRequesters(store: ClientStore, show: (ids: string[]) => void): () => void {
  return store.select(
    (state) => ({
      ids: (state.progress.requests ?? [])
        .flatMap((request) => (request.asker === null ? [] : [request.asker]))
        .join(','),
    }),
    ({ ids }) => show(ids === '' ? [] : ids.split(',')),
  );
}
