import { OVERLAY_HEX, type OverlayColor, type OverlayId } from '../../render/overlayColors';
import type { StringKey } from '../strings';

export const OVERLAY_IDS: readonly OverlayId[] = [
  'normal',
  'evaluation',
  'price',
  'hotel',
  'noise',
  'dirt',
];

export interface LegendEntry {
  label: StringKey;
  color: OverlayColor;
  hex: string;
}

function entry(label: StringKey, color: OverlayColor): LegendEntry {
  return { label, color, hex: OVERLAY_HEX[color] };
}

const HEAT_LEGEND: readonly LegendEntry[] = [
  entry('overlay.heat.high', 'cloth-red'),
  entry('overlay.heat.mid', 'lamp'),
  entry('overlay.heat.low', 'leaf'),
];

const LEGENDS: Record<Exclude<OverlayId, 'normal'>, readonly LegendEntry[]> = {
  evaluation: [
    entry('value.evaluation.good', 'sky-deep'),
    entry('value.evaluation.fair', 'lamp'),
    entry('value.evaluation.poor', 'cloth-red'),
    entry('value.evaluation.none', 'gray'),
  ],
  price: [
    entry('value.price.high', 'cloth-red'),
    entry('value.price.normal', 'leaf'),
    entry('value.price.low', 'sky-deep'),
    entry('value.price.minimum', 'lamp'),
  ],
  hotel: [
    entry('value.room.clean', 'leaf'),
    entry('value.room.occupied', 'sky-deep'),
    entry('value.room.dirty', 'dusk'),
    entry('value.room.infested', 'cloth-red'),
  ],
  noise: HEAT_LEGEND,
  dirt: HEAT_LEGEND,
};

/** The legend lines of an overlay; Normal has none. */
export function legendOf(overlay: OverlayId): readonly LegendEntry[] {
  return overlay === 'normal' ? [] : LEGENDS[overlay];
}

/** Shift with the keys 1 to 6 picks the overlays in order (by key code, so any layout works). */
export function overlayForKeyCode(code: string): OverlayId | null {
  const match = /^(?:Digit|Numpad)([1-6])$/.exec(code);
  return match ? (OVERLAY_IDS[Number(match[1]) - 1] ?? null) : null;
}
