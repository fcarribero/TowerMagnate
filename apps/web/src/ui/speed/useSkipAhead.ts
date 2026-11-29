import { useEffect, useRef, useState } from 'preact/hooks';
import type { GameConnection } from '../../net/gameConnection';
import { endsSkip, SKIP_SPEED, skipEndStep, type SkipTarget } from './skipAhead';
import type { GameSpeed } from './useGameSpeed';

interface ActiveSkip {
  target: SkipTarget;
  /** Null for a skip that ends on the next event. */
  endStep: number | null;
  /** The speed to go back to when the skip ends. */
  previous: number;
}

export interface SkipAhead {
  active: SkipTarget | null;
  start: (target: SkipTarget) => void;
  cancel: () => void;
}

/**
 * Runs the game at x20 until a chosen time or the next event, then goes back to the speed the
 * player had. Any event that ends a skip ends every kind of skip. Picking another speed or
 * pausing ends the skip too.
 */
export function useSkipAhead(connection: GameConnection, speed: GameSpeed): SkipAhead {
  const [skip, setSkip] = useState<ActiveSkip | null>(null);
  const current = useRef(skip);
  current.current = skip;
  const runAt = useRef(speed.runAt);
  runAt.current = speed.runAt;

  const finish = (): void => {
    const active = current.current;
    if (active === null) {
      return;
    }
    current.current = null;
    setSkip(null);
    runAt.current(active.previous);
  };

  useEffect(() => {
    if (skip === null) {
      return undefined;
    }
    const stopEvents = connection.onMessage((message) => {
      if (message.t === 'events' && message.p.events.some(endsSkip)) {
        finish();
      }
    });
    const stopStep = connection.store.select(
      (state) => state.step,
      (step) => {
        if (skip.endStep !== null && step >= skip.endStep) {
          finish();
        }
      },
    );
    return () => {
      stopEvents();
      stopStep();
    };
  }, [connection, skip]);

  // Pausing ends the skip and puts the old speed back under the pause.
  useEffect(() => {
    if (skip !== null && speed.paused) {
      finish();
    }
  }, [speed.paused]);

  // A speed the player picks ends the skip and stays.
  useEffect(() => {
    if (skip !== null) {
      current.current = null;
      setSkip(null);
    }
  }, [speed.picks]);

  return {
    active: skip?.target ?? null,
    start(target) {
      const step = connection.store.current?.latest.step;
      if (step === undefined) {
        return;
      }
      const previous = current.current?.previous ?? speed.speed;
      const next = { target, endStep: skipEndStep(target, step), previous };
      current.current = next;
      setSkip(next);
      speed.runAt(SKIP_SPEED);
      speed.setPaused(false);
    },
    cancel: finish,
  };
}
