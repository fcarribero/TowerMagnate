import { useEffect, useRef } from 'preact/hooks';
import type { PersonKind } from '@tower-magnate/shared';
import { drawPortrait, drawVehicle, portraitSize, VEHICLE_SIZE } from '../../render/personPortrait';
import { personLook } from '../../render/personLook';
import { t } from '../strings';

/** Each sprite pixel is drawn this many screen pixels wide, unless the caller asks for another size. */
export const PORTRAIT_SCALE = 3;

/** Screen pixels per sprite pixel in the people lists of the unit panels: always the same, whatever the zoom. */
export const IN_GAME_SIZE_PX = 2;

export interface PersonPortraitProps {
  id: string;
  kind: PersonKind;
  scale?: number;
  /** Draw at the fixed size of the people lists: IN_GAME_SIZE_PX screen pixels per sprite pixel. Ignores `scale`. */
  inGameSize?: boolean;
}

/** One standing person drawn the way the tower draws them. */
export function PersonPortrait({
  id,
  kind,
  scale = PORTRAIT_SCALE,
  inGameSize = false,
}: PersonPortraitProps) {
  const canvas = useRef<HTMLCanvasElement>(null);
  const size = portraitSize(personLook(id, kind, false, 'uniform'));
  useEffect(() => {
    if (canvas.current !== null) {
      drawPortrait(canvas.current, id, kind);
    }
  }, [id, kind]);
  return (
    <canvas
      ref={canvas}
      class="tm-unit__portrait"
      width={size.width}
      height={size.height}
      style={{
        width: inGameSize
          ? `${size.width * IN_GAME_SIZE_PX}px`
          : `calc(${size.width * scale} * var(--tm-px))`,
        height: inGameSize
          ? `${size.height * IN_GAME_SIZE_PX}px`
          : `calc(${size.height * scale} * var(--tm-px))`,
      }}
    />
  );
}

/** The vehicle a person came in, drawn the way it stands in its parking space. */
export function VehiclePortrait({
  look,
  scale = PORTRAIT_SCALE,
}: {
  look: number;
  scale?: number;
}) {
  const canvas = useRef<HTMLCanvasElement>(null);
  useEffect(() => {
    if (canvas.current !== null) {
      drawVehicle(canvas.current, look);
    }
  }, [look]);
  return (
    <canvas
      ref={canvas}
      class="tm-unit__portrait tm-person__vehicle"
      width={VEHICLE_SIZE.width}
      height={VEHICLE_SIZE.height}
      aria-label={t('window.person.vehicle')}
      role="img"
      style={{
        width: `calc(${VEHICLE_SIZE.width * scale} * var(--tm-px))`,
        height: `calc(${VEHICLE_SIZE.height * scale} * var(--tm-px))`,
      }}
    />
  );
}
