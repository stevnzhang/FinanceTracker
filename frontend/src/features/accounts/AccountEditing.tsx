import { useId, useState, type FormEvent, type ReactNode } from 'react'
import { AmountInput } from '../../design/AmountInput'
import { finishedAmount, typedAmount } from '../../design/amount'
import { Button } from '../../design/Button'
import { DatePicker } from '../../design/DatePicker'
import { addDays, entryDate, shortDay } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { CELL_INPUT, CellButton, CellInput, CellText } from '../../design/EditableCell'
import { FullScreen } from '../../design/FullScreen'
import { Input } from '../../design/Input'
import { DROPDOWN_BUTTON, DROPDOWN_BUTTON_QUIET } from '../../design/Menu'
import { Money } from '../../design/Money'
import { moneyText } from '../../design/moneyText'
import { FORM_ROW, FORM_ROW_LABEL_WIDE, FORM_ROWS, SETTINGS_ROW } from '../../design/patterns'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToast } from '../../design/useToast'
import { useToday } from '../ledger/useLedger'
import type { Account } from './accountTypes'
import { useAccountActions } from './useAccountData'

/** Runs an account change, showing what went wrong if the server refuses it */
type Run = (change: () => Promise<void>) => Promise<boolean>
type Props = { account: Account; run: Run }
type Field = 'name' | 'lastFour' | 'institution' | 'openingBalance'

/** A typed amount, − or - first for a negative one; null when nothing is typed */
function typedBalance(text: string): number | null {
  const digits = typedAmount(text)
  if (digits === '' || digits === '.') return null
  return (/^\s*[-−]/.test(text) ? -1 : 1) * Number(finishedAmount(digits))
}

/** An amount as it starts in a box: 5520.00, or −12.40 */
const boxText = (amount: number) => (amount < 0 ? '−' : '') + Math.abs(amount).toFixed(2)

const cents = (amount: number) => Math.round(amount * 100) / 100

/** What the account shows: a card's opening balance is the amount owed, so its sign flips */
const shownOf = (a: Account, amount: number) => (a.class === 'Liability' ? -amount : amount)

const startingLabel = (a: Account) => (a.class === 'Liability' ? 'Starting amount owed' : 'Starting balance')

const tracked = (a: Account) => a.trackedBy === 'Transactions'

/** Desktop: each detail is a cell that changes in place and saves at once, with Undo */
export function DesktopDetailRows({ account: a, run }: Props) {
  const actions = useAccountActions()
  const toast = useToast()
  const today = useToday()
  const [editing, setEditing] = useState<Field | null>(null)

  const save = async (patch: Parameters<typeof actions.update>[1], message: string) => {
    if (await run(() => actions.update(a, patch))) toast(message, () => void run(() => actions.update(a, {})))
  }

  const commit = (field: Field, text: string) => {
    setEditing(null)
    const typed = text.trim()
    if (field === 'name' && typed && typed !== a.name) void save({ name: typed }, `Renamed ${a.name} to ${typed}`)
    if (field === 'lastFour' && typed !== (a.lastFour ?? ''))
      void save({ lastFour: typed || null }, typed ? `Changed ${a.name} last 4 to ${typed}` : `Removed ${a.name} last 4`)
    if (field === 'institution' && typed !== (a.institution ?? ''))
      void save({ institution: typed || null }, typed ? `Changed ${a.name} bank to ${typed}` : `Removed ${a.name} bank`)
    const amount = field === 'openingBalance' ? typedBalance(text) : null
    if (amount !== null && shownOf(a, amount) !== a.openingBalance)
      void save(
        { openingBalance: shownOf(a, amount) },
        `Changed ${a.name} starting ${a.class === 'Liability' ? 'amount owed' : 'balance'} to ${moneyText(amount)}`,
      )
  }

  const cell = (field: Field, label: string, value: string, shown: ReactNode, inputMode: 'text' | 'numeric' | 'decimal' = 'text') => (
    <div className={SETTINGS_ROW}>
      <span className="text-text-muted">{label}</span>
      <span className="-mr-2.5 w-65 shrink-0">
        {a.archived ? (
          <CellText align="end">{shown}</CellText>
        ) : editing === field ? (
          <CellInput
            aria-label={label}
            align="end"
            inputMode={inputMode}
            placeholder={field === 'lastFour' || field === 'institution' ? 'Optional' : undefined}
            initial={value}
            onCommit={(text) => commit(field, text)}
            onCancel={() => setEditing(null)}
          />
        ) : (
          <CellButton align="end" onClick={() => setEditing(field)}>
            {shown}
          </CellButton>
        )}
      </span>
    </div>
  )
  const optional = (value: string | null) => value || <span className="text-text-faint">Optional</span>
  const opening = a.openingBalance ?? 0
  const date = a.openingDate ?? today

  return (
    <>
      {cell('name', 'Name', a.name, a.name)}
      {cell('lastFour', 'Last 4 digits', a.lastFour ?? '', optional(a.lastFour), 'numeric')}
      {cell('institution', 'Bank', a.institution ?? '', optional(a.institution))}
      {tracked(a) && (
        <>
          {cell('openingBalance', startingLabel(a), boxText(shownOf(a, opening)), <Money amount={shownOf(a, opening)} />, 'decimal')}
          <div className={SETTINGS_ROW}>
            <span className="text-text-muted">Starting date</span>
            <span className="-mr-2.5 flex w-65 shrink-0 flex-col">
              {a.archived ? (
                <CellText align="end">{shortDay(date, today)}</CellText>
              ) : (
                <DatePicker
                  title="Starting date"
                  value={date}
                  today={today}
                  max={today}
                  align="end"
                  onChange={(day) => day !== date && void save({ openingDate: day }, `Changed ${a.name} starting date to ${shortDay(day, today)}`)}
                >
                  {(trigger) => (
                    <CellButton align="end" open={trigger['aria-expanded']} aria-label={`Starting date: ${shortDay(date, today)}`} {...trigger}>
                      {shortDay(date, today)}
                    </CellButton>
                  )}
                </DatePicker>
              )}
            </span>
          </div>
        </>
      )}
    </>
  )
}

/** Phone: one row that opens the account's edit screen */
export function PhoneDetailsRow({ account: a, run }: Props) {
  const today = useToday()
  const [open, setOpen] = useState(false)
  const caption =
    tracked(a) && a.openingDate ? `Starts ${shortDay(a.openingDate, today)} at ${moneyText(shownOf(a, a.openingBalance ?? 0))}` : null

  if (a.archived) return null
  return (
    <>
      <button type="button" onClick={() => setOpen(true)} className={SETTINGS_ROW + ' w-full cursor-pointer text-left'}>
        <span className="flex flex-col gap-0.5">
          <span className="text-text-muted">Account details</span>
          {caption && <span className="text-caption text-text-muted">{caption}</span>}
        </span>
        <span aria-hidden="true" className="text-title text-chevron">
          ›
        </span>
      </button>
      {open && <EditAccountScreen account={a} run={run} onClose={() => setOpen(false)} />}
    </>
  )
}

/** Saves only what changed, as one change with one Undo */
function EditAccountScreen({ account: a, run, onClose }: Props & { onClose: () => void }) {
  const actions = useAccountActions()
  const toast = useToast()
  const today = useToday()
  const formId = useId()
  const [name, setName] = useState(a.name)
  const [lastFour, setLastFour] = useState(a.lastFour ?? '')
  const [bank, setBank] = useState(a.institution ?? '')
  const [opening, setOpening] = useState(a.openingBalance === null ? '' : boxText(shownOf(a, a.openingBalance)))
  const [date, setDate] = useState(a.openingDate ?? today)

  const typedOpening = typedBalance(opening)
  const next = {
    name: name.trim() || a.name,
    lastFour: lastFour.trim() || null,
    institution: bank.trim() || null,
    ...(tracked(a) && { openingBalance: typedOpening === null ? a.openingBalance : shownOf(a, typedOpening), openingDate: date }),
  }
  const changed = (Object.keys(next) as (keyof typeof next)[]).some((k) => next[k] !== a[k])

  const save = async (e: FormEvent) => {
    e.preventDefault()
    if (!changed) return
    if (await run(() => actions.update(a, next))) {
      onClose()
      toast(`Saved ${next.name}`, () => void run(() => actions.update(a, {})))
    }
  }

  const row = (label: string, box: ReactNode) => (
    <label className={FORM_ROW}>
      <span className={FORM_ROW_LABEL_WIDE}>{label}</span>
      {box}
    </label>
  )

  return (
    <FullScreen
      open
      title="Account"
      onCancel={onClose}
      action={
        <Button type="submit" form={formId} variant="quiet" disabled={!changed}>
          Save
        </Button>
      }
    >
      <form id={formId} onSubmit={(e) => void save(e)} className={FORM_ROWS}>
        {row('Name', <Input quiet value={name} onChange={(e) => setName(e.target.value)} className="text-right" />)}
        {row(
          'Last 4 digits',
          <Input quiet inputMode="numeric" value={lastFour} onChange={(e) => setLastFour(e.target.value)} placeholder="Optional" className="text-right" />,
        )}
        {row('Bank', <Input quiet value={bank} onChange={(e) => setBank(e.target.value)} placeholder="Optional" className="text-right" />)}
        {tracked(a) && (
          <>
            {row(
              startingLabel(a),
              <Input quiet inputMode="decimal" value={opening} onChange={(e) => setOpening(e.target.value)} className="text-right tabular-nums" />,
            )}
            <div className={FORM_ROW}>
              <span className={FORM_ROW_LABEL_WIDE}>Starting date</span>
              <span className="min-w-0 flex-1">
                <DatePicker title="Starting date" value={date} today={today} max={today} onChange={setDate}>
                  {(trigger) => (
                    <button type="button" aria-label={`Starting date: ${shortDay(date, today)}`} {...trigger} className={DROPDOWN_BUTTON_QUIET}>
                      <span className="min-w-0 flex-1 truncate text-right">{shortDay(date, today)}</span>
                      <span aria-hidden="true" className="text-caption text-text-faint">
                        ▾
                      </span>
                    </button>
                  )}
                </DatePicker>
              </span>
            </div>
          </>
        )}
      </form>
    </FullScreen>
  )
}

/** The account starts after its oldest confirmed transaction: one tap moves the start before it, keeping today's balance */
export function StartFixRow({ account: a, run }: Props) {
  const actions = useAccountActions()
  const toast = useToast()
  const today = useToday()
  const oldest = a.oldestTransactionDate
  if (a.archived || !tracked(a) || a.bankBalance != null || !oldest || !a.openingDate || oldest >= a.openingDate) return null

  const fix = async () => {
    let started: Account | undefined
    if (await run(async () => void (started = await actions.startBeforeHistory(a.id))) && started?.openingDate)
      toast(
        `${a.name} now starts ${shortDay(started.openingDate, today)} at ${moneyText(shownOf(a, started.openingBalance ?? 0))}`,
        () => void run(() => actions.update(a, {})),
      )
  }

  return (
    <div className={SETTINGS_ROW}>
      <span className="text-warning">Starts after your oldest transaction, {shortDay(oldest, today)}</span>
      <Button variant="secondary" size="small" className="shrink-0" onClick={() => void fix()}>
        Start {shortDay(addDays(oldest, -1), today)}
      </Button>
    </div>
  )
}

/** Only savings can move from balance to transaction tracking for now */
export const canTrack = (a: Account) => a.type === 'Savings' && !tracked(a) && !a.archived

/** Starts tracking a savings account by its transactions, asking first when past transfers make it permanent */
export function TrackRow({ account: a, run }: Props) {
  const actions = useAccountActions()
  const toast = useToast()
  const today = useToday()
  const desktop = useIsDesktop()
  const [draft, setDraft] = useState<string | null>(null)
  const [date, setDate] = useState(today)
  const [asking, setAsking] = useState(false)
  if (!canTrack(a)) return null

  const balance = draft === null ? null : typedBalance(draft)
  const open = () => {
    setDraft('')
    setDate(today)
  }
  const start = async () => {
    setAsking(false)
    if (balance === null) return
    if (await run(() => actions.update(a, { trackedBy: 'Transactions', openingBalance: balance, openingDate: date }))) {
      setDraft(null)
      // Past transfers added to it can't be taken back, so only an account without any offers Undo
      if (!a.hasHistory) toast(`${a.name} is now tracked by transactions`, () => void run(() => actions.update(a, {})))
    }
  }
  const submit = () => {
    if (balance === null) return
    if (a.hasHistory) setAsking(true)
    else void start()
  }

  const day = (className: string) => (
    <DatePicker title="Starting date" value={date} today={today} max={today} align="end" onChange={setDate}>
      {(trigger) => (
        <button type="button" aria-label={`Starting date: ${entryDate(date, today)}`} {...trigger} className={className}>
          <span className="min-w-0 flex-1 truncate text-right">{entryDate(date, today)}</span>
          <span aria-hidden="true" className="text-caption text-text-faint">
            ▾
          </span>
        </button>
      )}
    </DatePicker>
  )
  const row = (
    <div className={SETTINGS_ROW + (desktop && draft !== null ? ' flex-wrap' : '')}>
      <span className="flex flex-col gap-0.5">
        <span className="text-text-muted">Track transactions</span>
        {desktop && draft !== null && <span className="text-caption text-text-muted">Its balance on a day before your first import</span>}
      </span>
      {desktop && draft !== null ? (
        <span className="ml-auto flex flex-wrap items-center justify-end gap-2">
          <span className="w-32">
            <input
              autoFocus
              autoComplete="off"
              aria-label="Starting balance"
              placeholder="0.00"
              inputMode="decimal"
              value={draft}
              onChange={(e) => setDraft(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter') submit()
                if (e.key === 'Escape') setDraft(null)
              }}
              className={CELL_INPUT + ' text-right tabular-nums'}
            />
          </span>
          <span className="w-36">{day(DROPDOWN_BUTTON)}</span>
          <Button variant="secondary" size="small" onClick={() => setDraft(null)}>
            Cancel
          </Button>
          <Button size="small" disabled={balance === null} onClick={submit}>
            Start
          </Button>
        </span>
      ) : (
        <Button variant="secondary" size="small" onClick={open}>
          Start
        </Button>
      )}
    </div>
  )

  return (
    <>
      {row}
      {!desktop && draft !== null && (
        <FullScreen
          open
          title="Track transactions"
          onCancel={() => setDraft(null)}
          action={
            <Button variant="quiet" disabled={balance === null} onClick={submit}>
              Start
            </Button>
          }
        >
          <div className="flex flex-col gap-4 pt-2">
            <div className="flex flex-col items-center gap-2.5">
              <span className="text-label text-text-muted">Starting balance</span>
              <AmountInput size="big" aria-label="Starting balance" value={draft} onChange={setDraft} />
              <span className="text-caption text-text-muted">Its balance on a day before your first import</span>
            </div>
            <div className={FORM_ROWS}>
              <div className={FORM_ROW}>
                <span className={FORM_ROW_LABEL_WIDE}>Starting date</span>
                <span className="min-w-0 flex-1">{day(DROPDOWN_BUTTON_QUIET)}</span>
              </div>
            </div>
          </div>
        </FullScreen>
      )}
      <Dialog open={asking} onClose={() => setAsking(false)} title="Track transactions?">
        <div className="flex flex-col gap-4">
          <p className="text-body">Past transfers with {a.name} are added to it. This can't be undone.</p>
          <div className="flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setAsking(false)}>
              Cancel
            </Button>
            <Button onClick={() => void start()}>Start tracking</Button>
          </div>
        </div>
      </Dialog>
    </>
  )
}

/** Type the real balance; the difference is added as a balance adjustment dated today */
export function AdjustRow({ account: a, balance, run, desktop }: Props & { balance: number; desktop: boolean }) {
  const actions = useAccountActions()
  const toast = useToast()
  const [draft, setDraft] = useState<string | null>(null)
  if (a.archived || !tracked(a) || a.bankBalance != null) return null

  const shown = shownOf(a, balance)
  const typed = draft === null ? null : typedBalance(draft)
  const diff = typed === null ? 0 : cents(shownOf(a, typed) - balance)
  const label = a.class === 'Liability' ? 'What you owe today' : 'Balance today'
  const line = draft !== null && diff !== 0 && <span className="text-caption text-text-muted">Adjustment {moneyText(diff, { signed: true })}, dated today</span>

  const save = async () => {
    if (typed === null || diff === 0) return
    let added: { id: string; amount: number } | undefined
    if (await run(async () => void (added = await actions.adjust(a.id, shownOf(a, typed))))) {
      setDraft(null)
      const id = added!.id
      toast(`Added a ${moneyText(added!.amount, { signed: true })} balance adjustment`, () => void run(() => actions.removeTransaction(id)))
    }
  }

  if (!desktop)
    return (
      <>
        <div className={SETTINGS_ROW}>
          <span className="text-text-muted">Adjust balance</span>
          <Button variant="secondary" size="small" onClick={() => setDraft(boxText(shown))}>
            Adjust
          </Button>
        </div>
        {draft !== null && (
          <FullScreen
            open
            title="Adjust balance"
            onCancel={() => setDraft(null)}
            action={
              <Button variant="quiet" disabled={diff === 0} onClick={() => void save()}>
                Save
              </Button>
            }
          >
            <div className="flex flex-col items-center gap-2.5 pt-2">
              <span className="text-label text-text-muted">{label}</span>
              {/* shortcut: AmountInput takes no minus sign, so an overdrawn balance can't be typed here; use the desktop row until it can */}
              <AmountInput size="big" aria-label={label} value={draft} onChange={setDraft} />
              {line}
            </div>
          </FullScreen>
        )}
      </>
    )

  return (
    <div className={SETTINGS_ROW}>
      <span className="flex flex-col gap-0.5">
        <span className="text-text-muted">Adjust balance</span>
        {line}
      </span>
      {draft === null ? (
        <Button variant="secondary" size="small" onClick={() => setDraft(boxText(shown))}>
          Adjust
        </Button>
      ) : (
        <span className="flex items-center gap-2">
          <input
            autoFocus
            autoComplete="off"
            aria-label={label}
            inputMode="decimal"
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            onFocus={(e) => e.currentTarget.select()}
            onKeyDown={(e) => {
              if (e.key === 'Enter') void save()
              if (e.key === 'Escape') setDraft(null)
            }}
            className={CELL_INPUT + ' w-40 text-right tabular-nums'}
          />
          <Button variant="secondary" size="small" onClick={() => setDraft(null)}>
            Cancel
          </Button>
          <Button size="small" disabled={diff === 0} onClick={() => void save()}>
            Save
          </Button>
        </span>
      )}
    </div>
  )
}
