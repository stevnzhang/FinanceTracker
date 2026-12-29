import { useState } from 'react'
import { shortDay } from '../../design/dates'
import { LoadError } from '../../design/LoadError'
import { MORE_ROW } from '../../design/patterns'
import { SkeletonRow } from '../../design/Skeleton'
import { useDrill } from '../home/useHome'
import type { RuleBody } from '../rules/useRules'
import { EditTransaction } from '../transactions/EditTransaction'
import { ProblemLine } from '../transactions/TransactionListParts'
import { TransactionListRow, type RowNames } from '../transactions/TransactionRow'
import { useTransactionEdits } from '../transactions/useTransactionEdits'
import { rowKey, type Transaction } from '../transactions/useTransactions'

const SHOWN = 3

type NeedsCategoryProps = {
  count: number
  from: string
  to: string
  today: string
  names: RowNames
  /** Opens the whole list */
  onAll: () => void
  /** The page holds the rule form, as this list goes once nothing needs a category */
  onAddRule: (initial: Partial<RuleBody>) => void
}

/** The newest few that need a category; a row opens to be edited, and saving a category brings up the next */
export function NeedsCategory({ count, from, to, today, names, onAll, onAddRule }: NeedsCategoryProps) {
  const list = useDrill({ kind: 'uncategorized' }, from, to)
  const edits = useTransactionEdits()
  const [editing, setEditing] = useState<Transaction | null>(null)
  const rows = list.data?.pages[0].items.slice(0, SHOWN)

  return (
    <>
      {edits.problem && <ProblemLine problem={edits.problem} onDismiss={edits.dismiss} />}
      {list.isError && !rows ? (
        <LoadError className="px-4 py-3" busy={list.isFetching} onRetry={() => void list.refetch()} />
      ) : !rows ? (
        <SkeletonRow />
      ) : (
        rows.map((t) => (
          <TransactionListRow
            key={rowKey(t)}
            transaction={t}
            names={names}
            accountChosen={false}
            date={shortDay(t.date, today)}
            onOpen={setEditing}
          />
        ))
      )}
      {count > SHOWN && (
        <button type="button" onClick={onAll} className={MORE_ROW + ' border-t border-divider'}>
          See all {count}
        </button>
      )}
      {editing && (
        <EditTransaction
          key={editing.id}
          transaction={editing}
          names={names}
          edits={edits}
          onClose={() => setEditing(null)}
          onAddRule={(initial) => {
            setEditing(null)
            onAddRule(initial)
          }}
        />
      )}
    </>
  )
}
