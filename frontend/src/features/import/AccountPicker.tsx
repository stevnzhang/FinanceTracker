import { CategoryIcon } from '../../design/CategoryIcon'
import { DROPDOWN_BUTTON_QUIET } from '../../design/Menu'
import { Picker } from '../../design/Picker'
import { useToday } from '../ledger/useLedger'
import { useAccountChoices } from '../quick-add/useQuickAddData'
import type { Preview } from './useImport'

type AccountPickerProps = { accounts: Preview['accounts']; value: string; onChange: (accountId: string) => void; disabled?: boolean; align?: 'end' }

/** The account a file goes into */
export function AccountPicker({ accounts, value, onChange, disabled, align }: AccountPickerProps) {
  const choices = useAccountChoices(useToday())
  const known = (id: string) => choices.accounts.find((a) => a.id === id)
  const options = accounts.map((a) => {
    const account = known(a.id)
    return account ? choices.choice(account) : { value: a.id, label: a.name }
  })
  const chosen = known(value)
  const name = chosen && accounts.find((a) => a.id === value)?.name

  return (
    <Picker title="Account" options={options} value={value} onChange={onChange} align={align}>
      {(trigger) => (
        <button type="button" aria-label={`Account: ${name ?? 'none chosen'}`} disabled={disabled} {...trigger} className={DROPDOWN_BUTTON_QUIET}>
          {chosen && <CategoryIcon icon={choices.choice(chosen).icon ?? 'misc'} size="menu" />}
          <span className={'min-w-0 flex-1 truncate ' + (name ? '' : 'text-text-muted')}>{name ?? 'Choose account'}</span>
          <span aria-hidden="true" className="text-caption text-text-faint">
            ▾
          </span>
        </button>
      )}
    </Picker>
  )
}
