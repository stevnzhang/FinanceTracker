import { useState } from 'react'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { shortDay } from '../../design/dates'
import { Money } from '../../design/Money'
import { LIST_CARD } from '../../design/patterns'
import { useToast } from '../../design/useToast'
import { useToday } from '../ledger/useLedger'
import { isNeutral, useItemLooks, useRecurringActions, type Item } from './useRecurring'

/** Items whose payments stopped, each with a way back */
export function InactiveList({ items, onOpen }: { items: Item[]; onOpen: (key: string) => void }) {
  const today = useToday()
  const looks = useItemLooks()
  const actions = useRecurringActions()
  const toast = useToast()
  const [error, setError] = useState('')
  const activate = async (item: Item) => {
    setError('')
    try {
      await actions.activate(item.key)
      // Its old date is a whole period past, which makes it inactive again
      toast(`${item.name} is active again`, () =>
        actions.edit(item.key, { type: null, categoryId: null, frequency: null, amount: null, nextDate: item.nextDate }),
      )
    } catch (e) {
      setError((e as Error).message)
    }
  }

  if (items.length === 0) return <p className="px-0.5 text-label text-text-muted">Nothing inactive</p>
  return (
    <>
      {error && <span className="text-label text-warning">{error}</span>}
      <div className={LIST_CARD + ' w-full divide-y divide-divider'}>
        {items.map((i) => (
          <div key={i.key} className="flex items-center gap-2 pr-3 hover:bg-surface-hover">
            <button type="button" onClick={() => onOpen(i.key)} className="flex min-h-14 min-w-0 flex-1 cursor-pointer items-center gap-3 py-2 pl-4 text-left text-body text-text">
              <CategoryIcon {...looks.icon(i)} size="row" />
              <span className="flex min-w-0 flex-1 flex-col">
                <span className="truncate font-medium">{i.name}</span>
                <span className="truncate text-caption text-text-muted">
                  <Money amount={i.amount} signed={i.type === 'Income'} transfer={isNeutral(i.type)} /> · Last paid {shortDay(i.lastDate, today)}
                </span>
              </span>
            </button>
            <Button variant="secondary" size="small" aria-label={`Mark ${i.name} as active`} onClick={() => void activate(i)}>
              Mark as active
            </Button>
          </div>
        ))}
      </div>
    </>
  )
}
