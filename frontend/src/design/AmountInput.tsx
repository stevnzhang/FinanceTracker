import type { InputHTMLAttributes, ReactNode } from 'react'
import { finishedAmount, typedAmount } from './amount'

type AmountInputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'size'> & {
  value: string
  onChange: (value: string) => void
  /** Shown before the dollar sign: − for money out, + for money in, nothing for transfers */
  sign?: '−' | '+' | ''
  /** large: the amount an entry form is about; field: the height of other inputs */
  size?: 'large' | 'field'
  /** Shown at the right end of the box, such as a suggested amount */
  suffix?: ReactNode
}

const SIZES = {
  large: 'h-16 text-title md:h-14',
  field: 'h-13 text-field font-semibold md:h-11 md:px-3.5',
} as const

/** The amount field of entry forms; the sign comes from the form, so only digits are typed */
export function AmountInput({ value, onChange, sign = '', size = 'large', suffix, onBlur, className, ...props }: AmountInputProps) {
  return (
    <div
      className={
        'flex items-center gap-1 rounded-lg border border-border-control bg-surface px-4 ' +
        'focus-within:border-2 focus-within:border-accent md:rounded-md ' +
        SIZES[size] + ' ' +
        (className ?? '')
      }
    >
      <span aria-hidden="true" className="font-semibold text-text-faint">
        {sign}$
      </span>
      <input
        inputMode="decimal"
        autoComplete="off"
        placeholder="0.00"
        value={value}
        onChange={(e) => onChange(typedAmount(e.target.value))}
        onBlur={(e) => {
          onChange(finishedAmount(value))
          onBlur?.(e)
        }}
        className={'h-full w-0 flex-1 bg-transparent outline-none ' + (size === 'large' ? 'font-bold md:font-semibold' : '')}
        {...props}
      />
      {suffix}
    </div>
  )
}
