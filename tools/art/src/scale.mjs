// The art is drawn at 12 px per tile, 1.5 times the old 8 px. Half rounds up.
export function scalePx(pixels) {
  return Math.round(pixels * 1.5);
}
