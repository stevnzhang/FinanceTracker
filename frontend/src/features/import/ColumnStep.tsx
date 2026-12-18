import { CategoryIcon } from '../../design/CategoryIcon'
import { Checkbox } from '../../design/Checkbox'
import { DROPDOWN_BUTTON_QUIET } from '../../design/Menu'
import { FORM_ROW, FORM_ROW_LABEL, FORM_ROWS } from '../../design/patterns'
import { Picker, type PickerOption } from '../../design/Picker'
import { SegmentedControl } from '../../design/SegmentedControl'
import { useToday } from '../ledger/useLedger'
import { useAccountChoices } from '../quick-add/useQuickAddData'
import { isComplete, type ColumnDraft } from './columnDraft'
import type { ColumnRole, Preview, PreviewFile } from './useImport'

const ROLES: PickerOption<ColumnRole>[] = [
  { value: 'Date', label: 'Date' },
  { value: 'Description', label: 'Description' },
  { value: 'Amount', label: 'Amount' },
  { value: 'Category', label: 'Category' },
  { value: 'Ignore', label: 'Ignore' },
]

type ColumnStepProps = {
  file: PreviewFile
  accounts: Preview['accounts']
  draft: ColumnDraft
  onChange: (draft: ColumnDraft) => void
}

/** Match a file's columns to what they mean, once per bank layout */
export function ColumnStep({ file, accounts, draft, onChange }: ColumnStepProps) {
  const choices = useAccountChoices(useToday())
  const columns = file.columns
  if (!columns) return null
  const accountName = accounts.find((a) => a.id === draft.accountId)?.name ?? ''
  const setRole = (index: number, role: ColumnRole) =>
    onChange({ ...draft, roles: draft.roles.map((r, i) => (i === index ? role : r)) })
  const known = (id: string) => choices.accounts.find((a) => a.id === id)
  const accountOptions = accounts.map((a) => {
    const account = known(a.id)
    return account ? choices.choice(account) : { value: a.id, label: a.name }
  })
  const chosen = known(draft.accountId)

  return (
    <div className="flex flex-col gap-4">
      <span className="text-body text-text-secondary">
        <strong className="font-semibold">{file.fileName}</strong> has columns we haven't seen. Match them once.
      </span>

      <div className={FORM_ROWS}>
        <div className={FORM_ROW}>
          <span className={FORM_ROW_LABEL}>Account</span>
          <span className="min-w-0 flex-1">
            <Picker title="Account" options={accountOptions} value={draft.accountId} onChange={(accountId) => onChange({ ...draft, accountId })}>
              {(trigger) => (
                <button type="button" aria-label={`Account: ${chosen ? accountName : 'none chosen'}`} {...trigger} className={DROPDOWN_BUTTON_QUIET}>
                  {chosen && <CategoryIcon icon={choices.choice(chosen).icon ?? 'misc'} size="menu" />}
                  <span className={'min-w-0 flex-1 truncate ' + (chosen ? '' : 'text-text-muted')}>{chosen ? accountName : 'Choose account'}</span>
                  <span aria-hidden="true" className="text-caption text-text-faint">
                    ▾
                  </span>
                </button>
              )}
            </Picker>
          </span>
        </div>
      </div>

      <div className="overflow-x-auto rounded-lg border border-border">
        <div className="flex min-w-fit">
          {columns.header.map((head, i) => {
            const role = draft.roles[i] ?? 'Ignore'
            return (
              <div key={i} className="flex min-w-32 flex-1 flex-col border-l border-divider first:border-l-0">
                <div className="border-b border-border bg-surface-hover p-2">
                  <Picker title={`Column ${head}`} options={ROLES} value={role} onChange={(r) => setRole(i, r)}>
                    {(trigger) => (
                      <button
                        type="button"
                        aria-label={`Column ${head}: ${ROLES.find((r) => r.value === role)?.label}`}
                        {...trigger}
                        className={
                          'flex h-8 w-full cursor-pointer items-center justify-between gap-1 rounded-md border border-border-control bg-surface px-2 text-label ' +
                          (role === 'Ignore' ? 'text-text-muted' : 'font-semibold text-accent-strong')
                        }
                      >
                        <span className="truncate">{ROLES.find((r) => r.value === role)?.label}</span>
                        <span aria-hidden="true" className="text-micro text-text-muted">
                          ▾
                        </span>
                      </button>
                    )}
                  </Picker>
                </div>
                <span className="truncate px-2.5 pt-2 pb-1 text-micro font-semibold text-text-muted">{head}</span>
                {columns.sample.map((row, r) => (
                  <span key={r} className="truncate px-2.5 py-1 font-mono text-caption text-text-secondary">
                    {row[i] || '—'}
                  </span>
                ))}
                <span className="h-1.5" />
              </div>
            )
          })}
        </div>
      </div>

      {draft.roles.includes('Amount') && (
        <div className="flex items-center gap-3 text-body">
          <span>Purchases in this file are</span>
          <div className="w-48">
            <SegmentedControl
              label="Purchases"
              options={[
                { value: 'positive', label: 'positive' },
                { value: 'negative', label: 'negative' },
              ]}
              value={draft.purchasesPositive ? 'positive' : 'negative'}
              onChange={(v) => onChange({ ...draft, purchasesPositive: v === 'positive' })}
            />
          </div>
        </div>
      )}

      <label className="flex w-fit cursor-pointer items-center gap-2.5 text-body">
        <Checkbox checked={draft.save} onChange={(save) => onChange({ ...draft, save })} />
        Remember these columns{accountName && ` for ${accountName}`}
      </label>

      {!isComplete(draft.roles) && (
        <span role="alert" className="text-label text-warning">
          Needs a Date, a Description and an Amount.
        </span>
      )}
    </div>
  )
}
