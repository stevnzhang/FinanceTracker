import { useState } from 'react'
import { useNavigate } from 'react-router'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { daysBetween, shortDay } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { Icon } from '../../design/Icon'
import type { IconName } from '../../design/icons'
import { LoadError } from '../../design/LoadError'
import { MenuOption } from '../../design/Menu'
import { Money } from '../../design/Money'
import { MonthBars } from '../../design/MonthBars'
import { LIST_CARD } from '../../design/patterns'
import { Popover } from '../../design/Popover'
import { Skeleton } from '../../design/Skeleton'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToast } from '../../design/useToast'
import { useToday } from '../ledger/useLedger'
import { RuleDialog } from '../rules/RuleDialog'
import type { RuleBody } from '../rules/useRules'
import { ChargeEditor } from './ChargeEditor'
import { ItemEditDialog } from './ItemEditDialog'
import { FREQUENCY_LABELS, isNeutral, TYPE_LABELS, useItemLooks, useRecurringActions, useRecurringHistory, type Item } from './useRecurring'

/** One item: what is expected next, what it came to each month and every charge, which opens to edit */
export function ItemScreen({ item, onBack }: { item: Item; onBack: () => void }) {
  const today = useToday()
  const navigate = useNavigate()
  const looks = useItemLooks()
  const history = useRecurringHistory(item.key)
  const [editing, setEditing] = useState(false)
  const [charge, setCharge] = useState<string | null>(null)
  const [ruleFor, setRuleFor] = useState<Partial<RuleBody> | null>(null)
  const data = history.data
  const neutral = isNeutral(item.type)
  const facts = [FREQUENCY_LABELS[item.frequency], looks.accountName(item.accountId), item.transferAccountId ? '' : looks.categoryName(item.categoryId)]

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-4 pb-4 md:max-w-none md:gap-5">
      <header className="flex h-header items-center justify-between md:h-auto">
        <button type="button" onClick={onBack} className="flex min-h-11 cursor-pointer items-center text-body font-medium text-accent">
          ‹ Recurring
        </button>
        <ItemMenu item={item} onEdit={() => setEditing(true)} onHidden={onBack} />
      </header>
      <div className="flex items-center gap-3">
        <CategoryIcon {...looks.icon(item)} size="picker" />
        <div className="flex min-w-0 flex-1 flex-col">
          <span className="text-label text-text-muted">{TYPE_LABELS[item.type]}</span>
          <h1 className="text-title font-semibold break-words">{item.name}</h1>
          <span className="text-label text-text-muted">{facts.filter(Boolean).join(' · ')}</span>
        </div>
      </div>
      <div className="flex items-center gap-3 rounded-lg bg-accent-tint px-4 py-2.5">
        <Icon name="calendar" className="text-accent-strong" />
        <p className="flex min-w-0 flex-1 flex-col">
          <span className="text-body font-semibold">{expected(item, today)}</span>
          <span className="text-caption text-text-muted">{shortDay(item.nextDate, today)}</span>
        </p>
        <p className="flex flex-col items-end">
          <Money amount={item.amount} signed={item.type === 'Income'} className="text-heading font-semibold" />
          {data?.estimated && <span className="text-caption text-text-muted">Estimated</span>}
        </p>
      </div>
      {item.type === 'CardPayment' && item.transferAccountId && (
        <Button variant="secondary" className="md:self-center" onClick={() => navigate(`/transactions?account=${item.transferAccountId}`)}>
          View card activity
        </Button>
      )}
      {history.isError && !data ? (
        <LoadError busy={history.isFetching} onRetry={() => void history.refetch()} />
      ) : !data ? (
        <Skeleton className="h-48 w-full rounded-lg" />
      ) : (
        <>
          <div className={LIST_CARD + ' flex flex-col gap-5 p-4'}>
            {!neutral && data.total > 0 && (
              <p className="flex flex-col border-b border-divider pb-4">
                <span className="text-label text-text-muted">
                  You've {item.type === 'Income' ? 'earned' : 'spent'} over {data.over} {data.over === 1 ? 'month' : 'months'}
                </span>
                <Money amount={data.total} className="text-figure font-semibold" />
              </p>
            )}
            <MonthBars label="By month" months={data.months} />
          </div>
          <section className="flex flex-col gap-2">
            <h2 className="px-0.5 text-heading font-semibold">Past transactions</h2>
            <div className={LIST_CARD + ' divide-y divide-divider'}>
              {data.charges.map((c) => (
                <button
                  key={c.transactionId}
                  type="button"
                  onClick={() => setCharge(c.transactionId)}
                  className="flex min-h-14 w-full cursor-pointer items-center gap-3 px-4 py-2 text-left text-body text-text hover:bg-surface-hover"
                >
                  <span className="flex min-w-0 flex-1 flex-col">
                    <span className="truncate font-medium">{item.name}</span>
                    <span className="text-label text-text-muted">{shortDay(c.date, today)}</span>
                  </span>
                  <span className="relative flex items-center gap-1.5 text-text-muted">
                    <Mark name="recurring" label="Recurring" />
                    {(neutral || c.ignored) && <Mark name="ignored" label={neutral ? 'Not counted as spending' : 'Ignored'} />}
                    <Money
                      amount={c.amount}
                      signed={item.type === 'Income' && !c.ignored}
                      transfer={neutral}
                      className={'ml-0.5 font-semibold ' + (neutral || c.ignored || item.type === 'Income' ? '' : 'text-text')}
                    />
                  </span>
                  <span aria-hidden="true" className="text-title text-chevron">
                    ›
                  </span>
                </button>
              ))}
            </div>
          </section>
        </>
      )}
      <ItemEditDialog item={editing ? item : null} onClose={() => setEditing(false)} />
      {charge && <ChargeEditor key={charge} id={charge} onClose={() => setCharge(null)} onAddRule={setRuleFor} />}
      {ruleFor && <RuleDialog initial={ruleFor} onClose={() => setRuleFor(null)} onSaved={() => setCharge(null)} />}
    </div>
  )
}

function Mark({ name, label }: { name: IconName; label: string }) {
  return (
    <span data-tooltip={label} className="flex">
      <Icon name={name} size={16} />
      <span className="sr-only">{label}</span>
    </span>
  )
}

function expected(item: Item, today: string) {
  const days = daysBetween(today, item.nextDate)
  if (days === 0) return 'Due today'
  if (days === 1) return 'Coming up tomorrow'
  if (days > 1) return `Coming up in ${days} days`
  return `Expected ${days === -1 ? 'yesterday' : `${-days} days ago`}`
}

/** ⋯ keeps Not recurring two taps away, under it on desktop and in a sheet on the phone */
function ItemMenu({ item, onEdit, onHidden }: { item: Item; onEdit: () => void; onHidden: () => void }) {
  const desktop = useIsDesktop()
  const actions = useRecurringActions()
  const toast = useToast()
  const [open, setOpen] = useState(false)
  const [error, setError] = useState('')
  const close = () => setOpen(false)
  const hide = async () => {
    close()
    try {
      await actions.hide(item.key)
      onHidden()
      toast(`Removed ${item.name} from Recurring`, () => actions.restore(item.key))
    } catch (e) {
      setError((e as Error).message)
    }
  }
  const choices = (
    <>
      <MenuOption
        label="Edit"
        onSelect={() => {
          close()
          onEdit()
        }}
      />
      <MenuOption label={<span className="text-warning">Not recurring</span>} onSelect={() => void hide()} />
    </>
  )

  return (
    <span className="relative flex items-center gap-2">
      {error && <span className="text-label text-warning">{error}</span>}
      <button
        type="button"
        aria-label={`More for ${item.name}`}
        onClick={() => setOpen(!open)}
        className="flex size-11 cursor-pointer items-center justify-center rounded-md text-title text-text-muted hover:bg-surface-hover"
      >
        ⋯
      </button>
      {desktop ? (
        open && (
          <Popover role="listbox" label={`More for ${item.name}`} align="end" width="w-44" onClose={close}>
            {choices}
          </Popover>
        )
      ) : (
        <Dialog open={open} onClose={close} title={item.name}>
          <div role="listbox" aria-label={`More for ${item.name}`} className="flex flex-col">
            {choices}
          </div>
        </Dialog>
      )}
    </span>
  )
}
