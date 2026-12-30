// Class lists for patterns that are plain elements rather than components of their own

/** One row of a settings list: the label on the left, its control on the right */
export const SETTINGS_ROW =
  'flex min-h-16 items-center justify-between gap-3 border-b border-divider px-3.5 py-2.5 last:border-0 md:min-h-13 md:px-0 md:py-1.5'

/** A footer pinned to the bottom of a sheet or dialog, over its bottom padding, so its button is always in view */
export const SHEET_FOOTER =
  'sticky -bottom-6 -mx-5 mt-auto -mb-6 border-t border-divider bg-surface px-5 pt-3 pb-6 md:-mx-6 md:px-6 md:pt-4'

/** A day's heading in a transaction list, such as "Monday, Jan 25"; on phone it sits above the day's card */
export const DAY_HEADER = 'flex h-9.5 items-end px-1 pb-1.5 text-label font-semibold text-text-secondary md:px-5 md:pb-1'

/** A phone list's card: rows with lines between them, as each day's transactions */
export const LIST_CARD = 'overflow-hidden rounded-lg border border-border bg-surface'

/** A card of form rows on a phone edit screen, with lines between the rows; it doesn't clip, so suggestions can hang below a row */
export const FORM_ROWS = 'flex flex-col divide-y divide-divider rounded-lg border border-border bg-surface'

/** One row of FORM_ROWS: its label on the left (FORM_ROW_LABEL), its box filling the rest */
export const FORM_ROW = 'flex min-h-16 items-center gap-2 px-2.5 py-1.5'

export const FORM_ROW_LABEL = 'w-20 shrink-0 pl-1 text-body text-text-muted'

/** FORM_ROW_LABEL for longer labels, such as "Starting amount owed" */
export const FORM_ROW_LABEL_WIDE = 'w-32 shrink-0 pl-1 text-body text-text-muted'

/** The count on the Inbox place in the sidebar and tab bar */
export const NAV_BADGE = 'rounded-full bg-accent px-1.5 py-px text-micro font-semibold text-on-accent'

/** A small pill that marks a row that is unusual; add TAG_WARNING or TAG_DASHED */
const TAG = 'inline-flex items-center rounded-full border px-2 py-0.5 text-micro font-semibold whitespace-nowrap'

/** Needs a look, such as "Possible duplicate" */
export const TAG_WARNING = TAG + ' border-transparent bg-warning-tint text-warning'

/** Left out, such as "Already imported": no fill, a dashed edge */
export const TAG_DASHED = TAG + ' border-dashed border-border-control text-text-muted'

/** A bank's name for a payee, as it appears on statements, such as "UBER *TRIP" */
export const BANK_NAME_CHIP = 'rounded-sm bg-surface-subtle px-1.5 py-0.5 font-mono text-caption text-text-secondary'

/** A tag's pill: its colored dot and name */
export const TAG_CHIP = 'inline-flex max-w-full items-center gap-1.5 rounded-full border border-border pl-2 text-label font-medium whitespace-nowrap'

/** A key as printed on the keyboard, in the list of shortcuts */
export const KEY_CHIP =
  'inline-flex h-6 min-w-6 items-center justify-center rounded-sm border border-border-control bg-surface-subtle px-1.5 font-mono text-caption'

/** Where CSV files are dropped; add DROP_ZONE_OVER while a file is held over it */
export const DROP_ZONE =
  'flex h-50 flex-col items-center justify-center gap-3 rounded-lg border-2 border-dashed border-border-control bg-surface-hover'

export const DROP_ZONE_OVER = 'border-accent bg-accent-tint'

/** Stays at the foot of the screen while rows are ticked: how many, then what to do with them */
export const SELECTION_BAR =
  'sticky bottom-[calc(var(--spacing-tabbar)+0.5rem)] z-10 flex items-center gap-2 rounded-lg border border-border-control bg-surface py-2.5 pr-2.5 pl-4 shadow-lifted md:bottom-4 md:pr-5 md:pl-5'

/** The last row of a shortened list, such as See more */
export const MORE_ROW = 'flex min-h-11 w-full cursor-pointer items-center justify-center text-body font-semibold text-accent hover:bg-surface-hover'
