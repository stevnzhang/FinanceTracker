type SegmentedControlProps<T extends string> = {
  /** Read by screen readers, such as "Money direction" */
  label: string
  options: { value: NoInfer<T>; label: string }[]
  value: T
  onChange: (value: NoInfer<T>) => void
}

/** Two or three choices side by side, such as Spent / Received */
export function SegmentedControl<T extends string>({ label, options, value, onChange }: SegmentedControlProps<T>) {
  return (
    <div
      role="radiogroup"
      aria-label={label}
      className="grid auto-cols-fr grid-flow-col rounded-lg bg-segment-track p-1"
    >
      {options.map((o) => {
        const on = o.value === value
        return (
          <button
            key={o.value}
            type="button"
            role="radio"
            aria-checked={on}
            onClick={() => onChange(o.value)}
            className={
              'h-10 cursor-pointer rounded-md text-body font-medium md:h-9 ' +
              (on ? 'bg-surface font-semibold text-text shadow-segment' : 'text-text-muted')
            }
          >
            {o.label}
          </button>
        )
      })}
    </div>
  )
}
