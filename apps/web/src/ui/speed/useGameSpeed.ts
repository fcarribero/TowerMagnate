import { useEffect, useState } from 'preact/hooks';
import { setAnimationPaused, setAnimationSpeed } from '../../render/animationClock';
import { isPlainShortcut } from '../keys';
import { loadSpeed, saveSpeed, speedForKeyCode } from './gameSpeed';
import type { SpeedControlsProps } from './SpeedControls';

export interface GameSpeed extends SpeedControlsProps {
  /** Runs the tower at `speed` and leaves the pause. */
  setSpeed: (speed: number) => void;
  /** Runs the tower at `speed` for now without remembering it or touching the pause. */
  runAt: (speed: number) => void;
  setPaused: (paused: boolean) => void;
  /** Goes up each time the player picks a speed, even the one already set. */
  picks: number;
}

/**
 * The player's game speed and pause. The speed is kept in the browser; the pause is not, so a
 * tower opened again runs at the speed picked last. Both are sent to the tower Worker whenever
 * the connection goes live, since a new Worker starts at speed 1.
 * Keys: Space pauses, Shift with 1 to 5 picks a speed.
 */
export function useGameSpeed(live: boolean, send: (speed: number) => void): GameSpeed {
  const [speed, setSpeedState] = useState<number>(loadSpeed);
  const [paused, setPaused] = useState(false);
  const [picks, setPicks] = useState(0);

  useEffect(() => {
    if (live) {
      send(paused ? 0 : speed);
    }
  }, [live, speed, paused]);

  useEffect(() => {
    setAnimationPaused(paused);
    return () => setAnimationPaused(false);
  }, [paused]);

  useEffect(() => {
    setAnimationSpeed(speed);
    return () => setAnimationSpeed(1);
  }, [speed]);

  const setSpeed = (next: number): void => {
    saveSpeed(next);
    setSpeedState(next);
    setPaused(false);
    setPicks((count) => count + 1);
  };
  const togglePause = (): void => setPaused((was) => !was);

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent): void => {
      if (!isPlainShortcut(event)) {
        return;
      }
      // A focused button already takes Space as its own click.
      const onButton = (event.target as { tagName?: string } | null)?.tagName === 'BUTTON';
      if (event.key === ' ' && !event.shiftKey && !onButton) {
        event.preventDefault();
        togglePause();
        return;
      }
      const picked = event.shiftKey ? null : speedForKeyCode(event.code);
      if (picked !== null) {
        event.preventDefault();
        setSpeed(picked);
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, []);

  return {
    speed,
    paused,
    onPick: setSpeed,
    onTogglePause: togglePause,
    setSpeed,
    runAt: setSpeedState,
    setPaused,
    picks,
  };
}
