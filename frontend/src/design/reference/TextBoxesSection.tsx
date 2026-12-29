import { AmountInput } from '../AmountInput'
import { CellButton, CellInput, CellText } from '../EditableCell'
import { Field, Input, SearchField } from '../Input'
import { Money } from '../Money'
import { Section, Labelled } from './parts'
import { useState } from 'react'

export function TextBoxesSection() {
  const [amount, setAmount] = useState('')
  const [small, setSmall] = useState('2000')
  const [big, setBig] = useState('45.00')

  return (
    <Section
      id="text-boxes"
      title="Text boxes"
      note="Input and AmountInput for everything typed, the password included. Text in boxes is 16px on phone so Safari never zooms. The label wraps the box."
    >
      <div className="grid gap-4 md:grid-cols-2">
        <Field label="Payee">
          <Input placeholder="Who was it?" />
        </Field>
        <Field label="Payee" hint="Filled from Uber">
          <Input defaultValue="Uber" />
        </Field>
        <Field label="Name" error="That name is already in use">
          <Input defaultValue="Checking" aria-invalid />
        </Field>
        <Field label="Disabled">
          <Input disabled value="Opening balance is set on the account" />
        </Field>
        <Field label="Amount · large">
          <AmountInput sign="−" value={amount} onChange={setAmount} />
        </Field>
        <Field label="Amount · large, with a suggestion">
          <AmountInput
            value=""
            onChange={() => {}}
            suffix={
              <span className="flex h-11 shrink-0 items-center rounded-full border border-accent-soft bg-accent-tint px-3.5 text-label font-semibold text-accent-strong md:h-8 md:px-3">
                Pay off $150.00
              </span>
            }
          />
        </Field>
        <Field label="Amount · big, centered and underlined at the top of a phone edit screen">
          <AmountInput size="big" sign="−" value={big} onChange={setBig} />
        </Field>
        <Field label="Input · quiet, no border until hovered or focused (rows of an edit screen)">
          <Input quiet defaultValue="Dinner with Alex" />
        </Field>
        <Field label="Amount · field size">
          <AmountInput size="field" value={small} onChange={setSmall} />
        </Field>
        <Field label="Amount · quiet, for a row">
          <AmountInput size="quiet" value={small} onChange={setSmall} />
        </Field>
        <Field label="SearchField · list search, the icon inside the box">
          <SearchField placeholder="Search payee, notes, amount" />
        </Field>
      </div>
      <EditableCellDemo />
    </Section>
  )
}

function EditableCellDemo() {
  const [payee, setPayee] = useState('Blue Bottle Coffee')
  const [editing, setEditing] = useState(false)
  return (
    <Labelled label="Editable cells · desktop table cells that change in place: text until hovered, a box on hover or while open, a green box while typing (Enter or leaving saves, Esc cancels); CellText lines up what can't change" stretch>
      <div className="grid grid-cols-4 items-center gap-x-1 rounded-md border border-border p-2">
        {editing ? (
          <CellInput
            initial={payee}
            aria-label="Payee"
            onCommit={(text) => {
              setPayee(text.trim() || payee)
              setEditing(false)
            }}
            onCancel={() => setEditing(false)}
          />
        ) : (
          <CellButton className="font-medium" onClick={() => setEditing(true)}>
            {payee}
          </CellButton>
        )}
        <CellButton open>Restaurants</CellButton>
        <CellText className="text-text-muted">Transfer</CellText>
        <CellButton align="end">
          <Money amount={-6.5} signed className="font-semibold" />
        </CellButton>
      </div>
    </Labelled>
  )
}
