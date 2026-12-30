import { Icon } from '../../design/Icon'
import { SLICES } from '../../design/slices'

/** The sixteen colors a tag can have */
export function ColorSwatches({ value, onChange }: { value: number; onChange: (color: number) => void }) {
  return (
    <div role="group" aria-label="Color" className="grid grid-cols-8 gap-1">
      {SLICES.map((slice, i) => (
        <button
          key={i}
          type="button"
          aria-label={`Color ${i + 1}`}
          aria-pressed={value === i + 1}
          onClick={() => onChange(i + 1)}
          className="flex aspect-square cursor-pointer items-center justify-center rounded-full"
        >
          <span className="flex size-8 items-center justify-center rounded-full" style={{ background: slice.fill, color: slice.ink }}>
            {value === i + 1 && <Icon name="check" size={18} />}
          </span>
        </button>
      ))}
    </div>
  )
}
