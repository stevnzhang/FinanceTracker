import { useToday } from '../../features/ledger/useLedger'
import { addDays, dayHeader, entryDate } from '../dates'
import { Money } from '../Money'
import { Section, Sub, Row } from './parts'

export function MoneySection() {
  const today = useToday()
  const days = [today, addDays(today, -1), addDays(today, -3), `${Number(today.slice(0, 4)) - 1}-12-28`]

  return (
    <Section
      id="money"
      title="Money and dates"
      note="Always Money, never hand-formatted. Money out has a minus in neutral text; money in a plus in green. Lists never abbreviate."
    >
      <Row label="Out">
        <Money amount={-42.5} />
      </Row>
      <Row label="In, signed">
        <Money amount={3000} signed />
      </Row>
      <Row label="Transfer">
        <Money amount={-500} signed transfer />
      </Row>
      <Row label="Ignored">
        <Money amount={-42.5} signed muted />
      </Row>
      <Row label="Zero">
        <Money amount={0} signed />
      </Row>
      <Row label="Balance">
        <Money amount={12408.37} className="text-figure font-bold" />
      </Row>
      <Row label="Tile, abbreviated">
        <Money amount={12408.37} abbreviate /> · <Money amount={1250000} abbreviate />
      </Row>
      <Sub>Dates</Sub>
      {days.map((d) => (
        <Row key={d} label={dayHeader(d, today)}>
          {entryDate(d, today)} · {entryDate(d, today, { short: true })}
        </Row>
      ))}
    </Section>
  )
}
