import { Icon } from '../Icon'
import { Section } from './parts'

const WRITING = [
  ['Say exactly what happens', 'Import 42 transactions', 'Proceed'],
  ['Sentence case', 'Add account', 'Add Account'],
  ['Plain words', 'You owe $150.00', 'Liability balance −150.00'],
  ['Errors say what to do', 'Pick two different accounts', 'Invalid input'],
  ['Toasts are one short sentence', 'Archived Visa', 'The account was archived successfully.'],
] as const

export function WritingSection() {
  return (
    <Section id="writing" title="Writing" note="Short, plain and specific. The words from the glossary, never jargon.">
      <div className="flex flex-col">
        {WRITING.map(([rule, good, bad]) => (
          <div key={rule} className="flex flex-col gap-1 border-b border-divider py-2.5 last:border-0 md:flex-row md:gap-4">
            <span className="font-semibold md:w-60 md:shrink-0">{rule}</span>
            <span className="flex flex-1 flex-wrap gap-x-4 gap-y-1">
              <span className="flex items-center gap-1.5 text-accent-strong">
                <Icon name="check" size={16} className="text-accent" />
                {good}
              </span>
              <span className="text-text-muted line-through">{bad}</span>
            </span>
          </div>
        ))}
      </div>
    </Section>
  )
}
