import { useQuery } from '@tanstack/react-query'
import { api } from '../../app/apiClient'
import { LoadError } from '../../design/LoadError'
import { checked } from '../ledger/apiResult'
import { useAccounts, useCategories, usePayees } from '../ledger/useLedger'
import type { RuleBody } from '../rules/useRules'
import { EditTransaction } from '../transactions/EditTransaction'
import { useTransactionEdits } from '../transactions/useTransactionEdits'

const byId = <T extends { id: string }>(list: T[]) => new Map(list.map((x) => [x.id, x]))

/** The Transactions edit screen over one charge of an item */
export function ChargeEditor({ id, onClose, onAddRule }: { id: string; onClose: () => void; onAddRule: (initial: Partial<RuleBody>) => void }) {
  const accounts = useAccounts()
  const categories = useCategories()
  const payees = usePayees()
  const edits = useTransactionEdits()
  const transaction = useQuery({
    queryKey: ['transactions', 'one', id],
    queryFn: async () => checked(await api.GET('/api/transactions/{id}', { params: { path: { id } } })),
    // The form copies what it opens with, so it never starts from an older copy
    gcTime: 0,
  })

  if (transaction.isError && !transaction.data) return <LoadError busy={transaction.isFetching} onRetry={() => void transaction.refetch()} />
  if (!transaction.data || !accounts.data || !categories.data || !payees.data) return null
  return (
    <EditTransaction
      transaction={transaction.data}
      names={{ accounts: byId(accounts.data), categories: byId(categories.data), payees: byId(payees.data) }}
      edits={edits}
      onClose={onClose}
      onAddRule={onAddRule}
    />
  )
}
