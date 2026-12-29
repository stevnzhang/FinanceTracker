import type { InputHTMLAttributes, ReactNode } from 'react'
import { finishedAmount, typedAmount } from './amount'

type AmountInputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'size'> & {
  value: string
  onChange: (value: string) => void
  /** Shown before the dollar sign: − for money out, + for money in, nothing for transfers */
  sign?: '−' | '+' | ''
  /** large: the amount an entry form is about; field: the height of other inputs; quiet: field without a border until hovered or focused, for a row; big: centered and underlined at the top of an edit screen */
  size?: 'large' | 'field' | 'quiet' | 'big'
  /** Shown at the right end of the box, such as a suggested amount */
  suffix?: ReactNode
}

const BOX = 'rounded-lg border border-border-control bg-surface px-4 focus-within:border-2 focus-within:border-accent md:rounded-md '

const SIZES = {
  large: BOX + 'h-16 text-title md:h-14',
  field: BOX + 'h-13 text-field font-semibold md:h-11 md:px-3.5',
  quiet: 'h-11 rounded-md border border-transparent px-2 text-field font-semibold hover:border-border-control focus-within:border-2 focus-within:border-accent',
  big: 'mx-auto h-16 border-b-2 border-border-control text-figure font-bold focus-within:border-accent',
} as const

/** The amount field of entry forms; the sign comes from the form, so only digits are typed */
export function AmountInput({ value, onChange, sign = '', size = 'large', suffix, onBlur, className, ...props }: AmountInputProps) {
  const big = size === 'big'
  return (
    <div className={`flex items-center gap-1 ${SIZES[size]} ${className ?? ''}`}>
      {/* The big amount's sign takes its color, as a shown amount's does */}
      <span aria-hidden="true" className={big ? '' : 'font-semibold text-text-faint'}>
        {sign}$
      </span>
      <input
        inputMode="decimal"
        autoComplete="off"
        placeholder="0.00"
        value={value}
        // The big amount is as wide as what is typed, so the sign stays beside the digits
        size={big ? Math.max(4, (value || '0.00').length) : undefined}
        onChange={(e) => onChange(typedAmount(e.target.value))}
        onBlur={(e) => {
          onChange(finishedAmount(value))
          onBlur?.(e)
        }}
        className={
          'h-full bg-transparent outline-none ' +
          (big ? 'w-auto tabular-nums' : 'w-0 flex-1 ' + (size === 'large' ? 'font-bold md:font-semibold' : ''))
        }
        {...props}
      />
      {suffix}
    </div>
  )
}
