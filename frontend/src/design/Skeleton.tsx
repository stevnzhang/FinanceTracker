/** A grey placeholder in the shape of content that is still loading; size it with className */
export function Skeleton({ className }: { className: string }) {
  // Two corner classes can't both apply, so the caller's own replaces the default
  const corners = className.includes('rounded-') ? '' : 'rounded-sm'
  return <span aria-hidden="true" className={`block animate-pulse bg-surface-subtle ${corners} ${className}`} />
}

/** A list row still loading: icon circle, two lines of text and an amount */
export function SkeletonRow({ icon = true }: { icon?: boolean }) {
  return (
    <span className="flex min-h-17 items-center gap-3 px-3.5 py-2.5 md:min-h-14 md:px-3">
      {icon && <Skeleton className="size-icon-list rounded-full" />}
      <span className="flex flex-1 flex-col gap-1.5">
        <Skeleton className="h-3.5 w-32" />
        <Skeleton className="h-3 w-20" />
      </span>
      <Skeleton className="h-3.5 w-16" />
    </span>
  )
}
