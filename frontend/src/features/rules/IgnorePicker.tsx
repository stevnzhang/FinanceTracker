import { DROPDOWN_BUTTON, DROPDOWN_BUTTON_QUIET } from '../../design/Menu'
import { Picker } from '../../design/Picker'
import { IGNORE_LABELS, type IgnoreLevel } from './useRules'

const OPTIONS = (Object.keys(IGNORE_LABELS) as IgnoreLevel[]).map((value) => ({ value, label: IGNORE_LABELS[value] }))

/** Off, from budget or from everything; quiet inside a card of rows */
export function IgnorePicker({ value, onChange, quiet = false }: { value: IgnoreLevel; onChange: (level: IgnoreLevel) => void; quiet?: boolean }) {
  return (
    <Picker title="Ignore" options={OPTIONS} value={value} onChange={onChange}>
      {(trigger) => (
        <button type="button" aria-label={`Ignore: ${IGNORE_LABELS[value]}`} {...trigger} className={quiet ? DROPDOWN_BUTTON_QUIET : DROPDOWN_BUTTON}>
          <span className="min-w-0 flex-1 truncate">{IGNORE_LABELS[value]}</span>
          <span aria-hidden="true" className="text-caption text-text-faint">
            ▾
          </span>
        </button>
      )}
    </Picker>
  )
}
