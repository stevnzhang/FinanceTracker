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
