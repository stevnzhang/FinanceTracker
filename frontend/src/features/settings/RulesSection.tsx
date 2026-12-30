import { useState } from 'react'
import { entryDate } from '../../design/dates'
import { LoadError } from '../../design/LoadError'
import { moneyText } from '../../design/moneyText'
import { TAG_WARNING } from '../../design/patterns'
import { SkeletonRow } from '../../design/Skeleton'
import { useToast } from '../../design/useToast'
import { useAccounts, useCategories, useToday } from '../ledger/useLedger'
import { RuleDialog } from '../rules/RuleDialog'
import { AMOUNT_LABELS, IGNORE_LABELS, useRuleActions, useRules, type Rule } from '../rules/useRules'
import { useTags } from '../tags/useTags'

/** Your rules, newest first; a row opens it to change or delete */
export function RulesSection() {
  const rules = useRules()
  const accounts = useAccounts()
  const categories = useCategories()
  const tags = useTags()
  const today = useToday()
  const toast = useToast()
  const actions = useRuleActions()
  const [opened, setOpened] = useState<Rule | null>(null)
  const [problem, setProblem] = useState<string | null>(null)

  if (rules.isError || accounts.isError || categories.isError || tags.isError)
    return (
      <LoadError
        className="py-3"
        busy={rules.isFetching}
        onRetry={() => {
          void rules.refetch()
          void accounts.refetch()
          void categories.refetch()
          void tags.refetch()
        }}
      />
    )
  if (!rules.data || !accounts.data || !categories.data || !tags.data) return <SkeletonRow />

  const remove = async (rule: Rule) => {
    setOpened(null)
    setProblem(null)
    try {
      await actions.remove(rule.id)
      toast('Deleted rule', () => actions.restore(rule.id))
    } catch (error) {
      setProblem((error as Error).message)
    }
  }

  return (
    <div className="flex flex-col">
      {problem && (
        <p role="alert" className="px-3.5 py-2 text-label text-warning md:px-0">
          {problem}
        </p>
      )}
      {rules.data.map((r) => {
        const category = categories.data.find((c) => c.id === r.categoryId)
        const conditions = [
          r.direction !== 'Any' && (r.direction === 'Out' ? 'Spent' : 'Received'),
          r.amount != null &&
            (r.amountMatch === 'Equal' ? '' : AMOUNT_LABELS[r.amountMatch].toLowerCase() + ' ') +
              moneyText(Number(r.amount)) +
              (r.amountTo != null ? ` and ${moneyText(Number(r.amountTo))}` : ''),
          r.accountId && accounts.data.find((a) => a.id === r.accountId)?.label,
          r.after && `after ${entryDate(r.after, today)}`,
        ]
        const tagNames = r.tagIds.flatMap((id) => tags.data.find((t) => t.id === id)?.name ?? []).join(', ')
        const effects = [category?.name, tagNames && `Tags: ${tagNames}`, r.payeeName && `Name: ${r.payeeName}`, r.ignore !== 'None' && `Ignore ${IGNORE_LABELS[r.ignore].toLowerCase()}`]
        return (
          <button
            key={r.id}
            type="button"
            onClick={() => setOpened(r)}
            className="flex min-h-15 cursor-pointer items-center gap-3 border-b border-divider px-3.5 py-2 text-left last:border-0 md:px-0"
          >
            <span className="flex min-w-0 flex-1 flex-col gap-0.5">
              <span className="truncate text-body font-medium">{[r.keyword && (r.nameMatch === 'Exactly' ? 'Exactly ' : '') + `"${r.keyword}"`, ...conditions].filter(Boolean).join(' · ')}</span>
              {effects.some(Boolean) && <span className="truncate text-caption text-text-muted">→ {effects.filter(Boolean).join(' · ')}</span>}
            </span>
            {(category?.archived || (r.tagIds.length > 0 && !effects.some(Boolean))) && <span className={TAG_WARNING}>Needs attention</span>}
            <span aria-hidden="true" className="text-title text-chevron">
              ›
            </span>
          </button>
        )
      })}
      {rules.data.length === 0 && <p className="px-3.5 py-4 text-body text-text-muted md:px-0">No rules yet. Add one from a transaction.</p>}
      {opened && <RuleDialog key={opened.id} rule={opened} onClose={() => setOpened(null)} onDelete={() => void remove(opened)} />}
    </div>
  )
}
