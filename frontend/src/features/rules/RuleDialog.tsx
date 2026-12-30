import { useId, useState, type ButtonHTMLAttributes, type FormEvent, type ReactNode } from 'react'
import { AmountInput } from '../../design/AmountInput'
import { amountValue } from '../../design/amount'
import { Button } from '../../design/Button'
import { CategoryIcon } from '../../design/CategoryIcon'
import { DatePicker } from '../../design/DatePicker'
import { entryDate, shortDay } from '../../design/dates'
import { Dialog } from '../../design/Dialog'
import { Icon } from '../../design/Icon'
import { iconOf } from '../../design/icons'
import { Input } from '../../design/Input'
import { Money } from '../../design/Money'
import { Picker, type PickerOption } from '../../design/Picker'
import { useIsDesktop } from '../../design/useIsDesktop'
import { iconKind } from '../ledger/iconKind'
import { useCategories, usePayees, useToday } from '../ledger/useLedger'
import { CategoryGrid } from '../quick-add/CategoryGrid'
import { useAccountChoices, type Category } from '../quick-add/useQuickAddData'
import { TagDot } from '../tags/TagChip'
import { TagPicker } from '../tags/TagPicker'
import { useTagged } from '../tags/useTags'
import { useAttempt } from '../settings/useCategorySettings'
import { AMOUNT_LABELS, IGNORE_LABELS, NAME_LABELS, useRuleActions, useRulePreview, type Rule, type RuleBody } from './useRules'

type RuleDialogProps = {
  /** The rule being changed; without it a new one starts with the name row alone, and a row added later is filled from initial */
  rule?: Rule
  initial?: Partial<RuleBody>
  onClose: () => void
  onSaved?: () => void
  onDelete?: () => void
}

const options = <T extends string>(labels: Record<T, string>) => (Object.keys(labels) as T[]).map((value) => ({ value, label: labels[value] }))
const typed = (amount: RuleBody['amount']) => (amount == null ? '' : Number(amount).toFixed(2))

/** Plain rows: when a transaction matches, then what to change; only the rows in use show, and every match is listed beside them */
export function RuleDialog({ rule, initial, onClose, onSaved, onDelete }: RuleDialogProps) {
  const formId = useId()
  const today = useToday()
  const desktop = useIsDesktop()
  const choices = useAccountChoices(today)
  const categories = useCategories()
  const payees = usePayees()
  const actions = useRuleActions()
  const { attempt, problem, busy } = useAttempt()
  const start: Partial<RuleBody> = rule ?? initial ?? {}

  const [id] = useState(() => crypto.randomUUID())
  const [on, setOn] = useState({
    name: !rule || rule.keyword !== null,
    amount: !!rule && rule.amount !== null,
    direction: !!rule && rule.direction !== 'Any',
    account: !!rule?.accountId,
    date: !!rule?.after,
    category: !!rule?.categoryId,
    rename: !!rule?.payeeName,
    ignore: !!rule && rule.ignore !== 'None',
    tags: !!rule?.tagIds.length,
  })
  const [keyword, setKeyword] = useState(start.keyword ?? '')
  const [nameMatch, setNameMatch] = useState(start.nameMatch ?? 'Contains')
  const [direction, setDirection] = useState<'In' | 'Out'>(start.direction === 'In' ? 'In' : 'Out')
  const [amountMatch, setAmountMatch] = useState(start.amountMatch ?? 'Equal')
  const [amount, setAmount] = useState(typed(start.amount))
  const [amountTo, setAmountTo] = useState(typed(start.amountTo))
  const [accountId, setAccountId] = useState(start.accountId ?? '')
  const [after, setAfter] = useState(start.after ?? null)
  const [categoryId, setCategoryId] = useState(start.categoryId ?? '')
  const [payeeName, setPayeeName] = useState(start.payeeName ?? '')
  const [ignore, setIgnore] = useState<'Budget' | 'Everything'>(start.ignore === 'Everything' ? 'Everything' : 'Budget')
  const [tagIds, setTagIds] = useState<string[]>(start.tagIds ?? [])
  // Deleted tags stay on a saved rule, but don't count and are left off a new one
  const tags = useTagged(tagIds)
  const [picking, setPicking] = useState(false)
  const [listing, setListing] = useState(false)

  const between = amountMatch === 'Between'
  const body: RuleBody = {
    keyword: on.name ? keyword.trim() : null,
    nameMatch,
    amount: on.amount ? amountValue(amount) : null,
    amountMatch,
    amountTo: on.amount && between ? amountValue(amountTo) : null,
    direction: on.direction ? direction : 'Any',
    accountId: on.account ? accountId || null : null,
    after: on.date ? after : null,
    categoryId: on.category ? categoryId || null : null,
    payeeName: on.rename ? payeeName.trim() || null : null,
    ignore: on.ignore ? ignore : 'None',
    tagIds: !on.tags ? [] : rule ? tagIds : tags.map((t) => t.id),
  }
  // A row left empty would silently match more, so it has to be filled or removed
  const amountDone = !on.amount || (body.amount != null && (!between || body.amountTo != null))
  const filled = (on.name || on.amount) && (!on.name || !!body.keyword) && amountDone && (!on.account || !!accountId) && (!on.date || !!after)
  const preview = useRulePreview(body, filled)
  const found = filled && preview.current ? preview.data : undefined

  const all = categories.data ?? []
  const category = all.find((c) => c.id === categoryId)
  const usable = all.filter((c) => c.role === null && !c.archived && !c.mergedIntoId)
  const of = (kind: Category['kind']) => usable.filter((c) => c.kind === kind)
  const names = new Map((payees.data ?? []).map((p) => [p.id, p.name]))

  const matched = !!found && (!!rule || found.matches > 0)
  const sets = (on.category || on.rename || on.ignore || on.tags) && (!on.category || !!categoryId) && (!on.rename || !!body.payeeName) && (!on.tags || tags.length > 0)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (!matched || !sets || busy) return
    if (await attempt(async () => void (await (rule ? actions.update(rule.id, body) : actions.create(id, body))))) {
      onClose()
      onSaved?.()
    }
  }

  const add = (key: keyof typeof on) => setOn({ ...on, [key]: true })
  const left = (names: Partial<Record<keyof typeof on, string>>) => options(names as Record<keyof typeof on, string>).filter((o) => !on[o.value])
  const remove = (key: keyof typeof on) => () => setOn({ ...on, [key]: false })
  const many = (n: number) => `${n.toLocaleString('en-US')} ${n === 1 ? 'transaction' : 'transactions'}`
  const matches = !found ? '' : found.matches === 0 ? 'No transaction matches' : `${many(found.matches)} ${found.matches === 1 ? 'matches' : 'match'}`
  const empty = !filled || (on.category && !categoryId) || (on.rename && !body.payeeName) || (on.tags && tags.length === 0)
  const count = !on.name && !on.amount ? 'Add a name or an amount' : empty ? 'Fill in or remove the empty row' : matched && sets ? `Changes ${many(found.changes)}` : desktop ? matches : ''
  const error = problem ?? (preview.isError && filled ? preview.error.message : null)
  const shown = filled ? (preview.data?.first ?? []) : []

  return (
    <Dialog
      open
      wide
      fullHeight
      onClose={onClose}
      title={rule ? 'Edit rule' : 'Create rule'}
      footer={
        <>
          <span aria-live="polite" className="mr-auto self-center text-label text-text-muted">
            {count}
          </span>
          <Button type="submit" form={formId} disabled={!matched || !sets || busy}>
            Save
          </Button>
        </>
      }
    >
      <form id={formId} onSubmit={submit} className="flex flex-col gap-5 md:grid md:h-rule-form md:grid-cols-5 md:gap-6">
        <div className="flex flex-col gap-6 md:col-span-3 md:min-h-0 md:overflow-y-auto">
          <Part
            title="When"
            addLabel="Add condition"
            left={left({ name: 'Name', amount: 'Amount', direction: 'Spent or received', account: 'Account', date: 'Date' })}
            onAdd={add}
          >
            {on.name && (
              <Row
                label="Name"
                how={<Choose title="Name" options={options(NAME_LABELS)} value={nameMatch} onChange={setNameMatch} quiet />}
                onRemove={remove('name')}
              >
                <Input quiet aria-label="Name to match" placeholder="Text to look for" value={keyword} onChange={(e) => setKeyword(e.target.value)} maxLength={100} className={QUIET_BOX} />
              </Row>
            )}
            {on.amount && (
              <Row
                label="Amount"
                how={<Choose title="Amount" options={options(AMOUNT_LABELS)} value={amountMatch} onChange={setAmountMatch} quiet />}
                onRemove={remove('amount')}
              >
                <AmountInput size="quiet" aria-label={between ? 'From amount' : 'Amount'} value={amount} onChange={setAmount} />
                {between && <AmountInput size="quiet" aria-label="To amount" value={amountTo} onChange={setAmountTo} />}
              </Row>
            )}
            {on.direction && (
              <Row label="Money" how="is" onRemove={remove('direction')}>
                <Choose
                  title="Spent or received"
                  options={[
                    { value: 'Out', label: 'Spent' },
                    { value: 'In', label: 'Received' },
                  ]}
                  value={direction}
                  onChange={setDirection}
                />
              </Row>
            )}
            {on.account && (
              <Row label="Account" how="is" onRemove={remove('account')}>
                <Choose title="Account" options={choices.accounts.map(choices.choice)} value={accountId} onChange={setAccountId} />
              </Row>
            )}
            {on.date && (
              <Row label="Date" how="after" onRemove={remove('date')}>
                <DatePicker title="Date is after" value={after ?? today} today={today} onChange={setAfter}>
                  {(trigger) => <Value {...trigger} label="Date is after" text={after ? entryDate(after, today) : 'Choose a date'} />}
                </DatePicker>
              </Row>
            )}
          </Part>
          <Part
            title="Then"
            addLabel="Add change"
            left={left({ category: 'Category', tags: 'Tags', rename: 'Rename', ignore: 'Ignore' })}
            onAdd={add}
          >
            {on.category && (
              <>
                <Row label="Category" onRemove={remove('category')}>
                  <Value
                    aria-expanded={picking || !categoryId}
                    onClick={() => setPicking(!picking)}
                    label="Category"
                    text={category ? category.name + (category.archived ? ' (archived)' : '') : 'Pick one'}
                    icon={category && <CategoryIcon icon={iconOf(category)} kind={iconKind(category)} size="menu" />}
                  />
                </Row>
                {(picking || !categoryId) && (
                  <div className="py-4">
                    <CategoryGrid
                      hideLabel
                      groups={[
                        { label: 'Spending', categories: of('Expense') },
                        { label: 'Income', income: true, categories: of('Income') },
                        { label: 'Not spending', categories: of('Transfer') },
                      ]}
                      value={categoryId}
                      onChange={(next) => {
                        setCategoryId(next)
                        setPicking(false)
                      }}
                    />
                  </div>
                )}
              </>
            )}
            {on.tags && (
              <Row label="Tags" onRemove={remove('tags')}>
                <TagPicker value={tagIds} onChange={setTagIds}>
                  {(trigger) => (
                    <Value
                      {...trigger}
                      label="Tags"
                      text={tags.map((t) => t.name).join(', ') || 'Pick tags'}
                      icon={tags.map((t) => <TagDot key={t.id} color={t.color} />)}
                    />
                  )}
                </TagPicker>
              </Row>
            )}
            {on.rename && (
              <Row label="Rename" onRemove={remove('rename')}>
                <Input quiet aria-label="New name" value={payeeName} onChange={(e) => setPayeeName(e.target.value)} placeholder="New name" className={QUIET_BOX} />
              </Row>
            )}
            {on.ignore && (
              <Row label="Ignore" onRemove={remove('ignore')}>
                <Choose
                  title="Ignore"
                  options={[
                    { value: 'Budget', label: IGNORE_LABELS.Budget },
                    { value: 'Everything', label: IGNORE_LABELS.Everything },
                  ]}
                  value={ignore}
                  onChange={setIgnore}
                />
              </Row>
            )}
          </Part>
          {error && (
            <p role="alert" className="text-label text-warning">
              {error}
            </p>
          )}
          {onDelete && (
            <button type="button" onClick={onDelete} className="min-h-11 cursor-pointer self-start text-body font-semibold text-danger">
              Delete rule
            </button>
          )}
        </div>
        <div className="flex flex-col md:col-span-2 md:min-h-0 md:border-l md:border-divider md:pl-6">
          {!desktop && matches && (
            <button type="button" aria-expanded={listing} onClick={() => setListing(!listing)} className="flex min-h-11 cursor-pointer items-center justify-between border-t border-divider text-body text-text-muted">
              {matches}
              <Icon name="chevronDown" size={18} className={'text-chevron transition-transform ' + (listing ? 'rotate-180' : '')} />
            </button>
          )}
          {(desktop || listing) && (
            <ul aria-label="Matches" className="flex flex-col divide-y divide-divider text-label md:min-h-0 md:overflow-y-auto">
              {shown.map((t) => {
                const only = t.lines.length === 1 ? all.find((c) => c.id === t.lines[0].categoryId) : undefined
                return (
                  <li key={t.id} className="flex min-h-11 items-center gap-2.5 py-1.5 md:pr-2">
                    <CategoryIcon icon={only ? iconOf(only) : 'unknown'} kind={iconKind(only)} size="menu" />
                      <span className="flex min-w-0 flex-1 flex-col">
                        <span className="truncate">{(t.payeeId && names.get(t.payeeId)) || t.bankName || 'No payee'}</span>
                        <span className="text-caption text-text-muted">{shortDay(t.date, today)}</span>
                      </span>
                      <Money amount={Number(t.amount)} signed />
                  </li>
                )
              })}
              {found && found.matches > shown.length && <li className="py-3 text-text-muted">Newest {shown.length} shown</li>}
            </ul>
          )}
        </div>
      </form>
    </Dialog>
  )
}

/** A quiet Input the size of the other rows' values, so their text lines up */
const QUIET_BOX = 'h-11! px-2! font-medium'

type PartProps<T extends string> = {
  title: string
  addLabel: string
  /** The rows not in use, listed under + */
  left: PickerOption<T>[]
  onAdd: (key: NoInfer<T>) => void
  children: ReactNode
}

/** When or Then: the rows in use with thin lines between them, then one + for the rest */
function Part<T extends string>({ title, addLabel, left, onAdd, children }: PartProps<T>) {
  return (
    <section aria-label={title} className="flex flex-col">
      <h3 className="mb-1 flex h-10 shrink-0 items-center rounded-md bg-surface-subtle px-3 text-body font-semibold max-md:-mx-3">{title}</h3>
      <div className="flex flex-col divide-y divide-divider md:px-3">{children}</div>
      {left.length > 0 && (
        <Picker title={addLabel} options={left} value={null} onChange={onAdd}>
          {(trigger) => (
            <button type="button" {...trigger} className="flex h-12 cursor-pointer items-center self-start text-body font-medium text-accent hover:text-accent-strong md:px-3">
              + {addLabel}
            </button>
          )}
        </Picker>
      )}
    </section>
  )
}

/** One condition or change in columns: its label, how it matches, its value and an × that takes it off the rule */
function Row({ label, how, onRemove, children }: { label: string; how?: ReactNode; onRemove: () => void; children: ReactNode }) {
  return (
    <div className="flex items-start py-1 text-body">
      <span className="flex h-11 w-19 shrink-0 items-center text-text-muted">{label}</span>
      {/* Phone: a change has no middle column, so long names fit */}
      <span className={'flex h-11 w-28 shrink-0 items-center text-text-muted ' + (how ? '' : 'max-md:hidden')}>{how}</span>
      <span className={'flex min-w-0 flex-1 flex-col ' + (how ? '' : 'max-md:-ml-2')}>{children}</span>
      <button
        type="button"
        aria-label={`Remove ${label.toLowerCase()}`}
        onClick={onRemove}
        className="-mr-3 flex size-touch shrink-0 cursor-pointer items-center justify-center text-heading leading-none text-text-faint hover:text-text md:mr-0"
      >
        ×
      </button>
    </div>
  )
}

type ValueProps = Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'type' | 'className'> & {
  label: string
  text: string
  icon?: ReactNode
  /** The small word before a value, such as contains */
  quiet?: boolean
}

/** A value that opens its choices, drawn as text with a small arrow */
function Value({ label, text, icon, quiet = false, ...trigger }: ValueProps) {
  return (
    <button
      type="button"
      aria-label={`${label}: ${text}`}
      {...trigger}
      className={'flex h-11 max-w-full min-w-0 cursor-pointer items-center gap-1 ' + (quiet ? 'hover:text-text' : 'rounded-md border border-transparent px-2 font-medium hover:border-border-control')}
    >
      {icon}
      <span className="min-w-0 truncate">{quiet ? text.toLowerCase() : text}</span>
      <Icon name="chevronDown" size={16} className="shrink-0 text-chevron" />
    </button>
  )
}

function Choose<T extends string>({ quiet, ...props }: { title: string; options: PickerOption<T>[]; value: T; onChange: (value: NoInfer<T>) => void; quiet?: boolean }) {
  return (
    <Picker {...props}>
      {(trigger) => <Value {...trigger} quiet={quiet} label={props.title} text={props.options.find((o) => o.value === props.value)?.label ?? 'Choose'} />}
    </Picker>
  )
}
