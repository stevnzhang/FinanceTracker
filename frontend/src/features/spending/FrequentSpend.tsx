import { Drawer } from '../../design/Drawer'
import { FullScreen } from '../../design/FullScreen'
import { Money } from '../../design/Money'
import { useIsDesktop } from '../../design/useIsDesktop'
import type { SpendingReport } from './useSpending'

type FrequentRowsProps = {
  rows: SpendingReport['frequent']
  payees: Map<string, { name: string }>
  /** Opens a payee's purchases */
  onOpen: (payeeId: string) => void
  className?: string
}

/** How many times, the payee over the average, and what it came to */
export function FrequentRows({ rows, payees, onOpen, className = '' }: FrequentRowsProps) {
  return rows.map((r) => (
    <button
      key={r.payeeId}
      type="button"
      onClick={() => onOpen(r.payeeId)}
      className={'flex w-full cursor-pointer items-center gap-3 py-3 text-left hover:bg-surface-hover active:bg-surface-subtle ' + className}
    >
      <span className="inline-flex size-icon-list shrink-0 items-center justify-center rounded-full bg-icon-circle text-label font-semibold text-accent">{r.count}×</span>
      <span className="flex min-w-0 flex-1 flex-col">
        <span className="truncate text-body font-medium">{payees.get(r.payeeId)?.name ?? 'No payee'}</span>
        <span className="text-caption text-text-muted">
          <Money amount={r.average} /> average
        </span>
      </span>
      <Money amount={r.total} className="text-body font-semibold" />
      <span aria-hidden="true" className="text-title text-chevron">
        ›
      </span>
    </button>
  ))
}

type FrequentListProps = FrequentRowsProps & {
  open: boolean
  onClose: () => void
  /** The period, such as "January 2027" */
  subtitle: string
}

/** Every frequent payee of the period, over Spending like its other lists */
export function FrequentList({ open, onClose, subtitle, ...rows }: FrequentListProps) {
  const desktop = useIsDesktop()
  const list = (
    <div className="flex flex-col divide-y divide-divider border-t border-divider">
      <FrequentRows {...rows} />
    </div>
  )
  if (desktop)
    return (
      <Drawer open={open} onClose={onClose} title="Frequent spend" subtitle={subtitle}>
        {list}
      </Drawer>
    )
  return (
    <FullScreen open={open} title="Frequent spend" onCancel={onClose} cancelLabel="Back">
      <span className="pb-3 text-label text-text-muted">{subtitle}</span>
      {list}
    </FullScreen>
  )
}
