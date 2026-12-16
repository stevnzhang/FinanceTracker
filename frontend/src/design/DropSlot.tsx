/** Where a dragged row will land: a quiet row in the shape of the rows around it, table on desktop and list in phone cards */
export function DropSlot({ size }: { size: 'table' | 'list' }) {
  if (size === 'table')
    return (
      <div aria-hidden="true" className="flex h-12 items-center gap-3 rounded-md bg-surface-hover pr-5.5 pl-7">
        <span className="size-8 shrink-0 rounded-full bg-border" />
        <span className="h-3 w-1/5 rounded-sm bg-border" />
        <span className="ml-6 h-3 w-1/6 rounded-sm bg-border" />
        <span className="flex-1" />
        <span className="h-3 w-18 rounded-sm bg-border" />
      </div>
    )
  return (
    <div aria-hidden="true" className="flex min-h-17 items-center gap-3 border-b border-divider bg-surface-hover px-3.5 py-2.5 last:border-0">
      <span className="size-icon-list shrink-0 rounded-full bg-border" />
      <span className="flex flex-1 flex-col gap-2">
        <span className="h-3 w-1/2 rounded-sm bg-border" />
        <span className="h-2.5 w-1/3 rounded-sm bg-border" />
      </span>
      <span className="h-3 w-14 rounded-sm bg-border" />
    </div>
  )
}
