/** A slice's fill and the color of an icon on it, whichever of the two is easier to see */
export type SliceColor = { fill: string; ink: string }

const DARK = 'var(--color-text)'
const WHITE = 'var(--color-on-accent)'
// The fills too dark for a dark icon
const ON_WHITE = [1, 6, 7, 10, 12, 13, 15]

/** Slice colors, largest first; past sixteen, what is left shares SLICE_OTHER */
export const SLICES: SliceColor[] = Array.from({ length: 16 }, (_, i) => ({
  fill: `var(--color-slice-${i + 1})`,
  ink: ON_WHITE.includes(i + 1) ? WHITE : DARK,
}))
export const SLICE_OTHER: SliceColor = { fill: 'var(--color-chart-usual)', ink: DARK }
