import { Button } from '../Button'
import { Dialog } from '../Dialog'
import { FullScreen } from '../FullScreen'
import { Field, Input } from '../Input'
import { useToast } from '../useToast'
import { Section } from './parts'
import { useState } from 'react'

export function DialogsSection() {
  const [open, setOpen] = useState(false)
  const [screen, setScreen] = useState(false)
  const toast = useToast()

  return (
    <Section
      id="dialogs"
      title="Dialogs and toasts"
      note="Dialogs are 480px and 96px from the top on desktop, bottom sheets on phone. The title and × stay put while the body scrolls; drag the sheet's header down to close. Toasts confirm with one sentence and always offer Undo, instead of asking first."
    >
      <div className="flex flex-wrap gap-3">
        <Button variant="secondary" onClick={() => setOpen(true)}>
          Open a dialog
        </Button>
        <Button variant="secondary" onClick={() => toast('Archived Visa', () => {})}>
          Show a toast
        </Button>
        <Button variant="secondary" onClick={() => setScreen(true)}>
          Open a full screen (phone)
        </Button>
      </div>
      <FullScreen
        open={screen}
        title="Transaction"
        onCancel={() => setScreen(false)}
        action={
          <Button variant="quiet" onClick={() => setScreen(false)}>
            Save
          </Button>
        }
      >
        <div className="flex flex-col gap-4">
          <Field label="Payee">
            <Input defaultValue="Blue Bottle Coffee" />
          </Field>
          <p className="text-caption text-text-muted">Phone screens that change one thing, such as a transaction: Cancel on the left, Save on the right, only the body scrolls.</p>
        </div>
      </FullScreen>
      <Dialog open={open} onClose={() => setOpen(false)} title="Add account">
        <div className="flex flex-col gap-4">
          <Field label="Name">
            <Input data-autofocus placeholder="Checking" />
          </Field>
          {['Institution', 'Last 4 digits', 'Opening balance', 'Opened', 'Notes'].map((l) => (
            <Field key={l} label={l}>
              <Input />
            </Field>
          ))}
          <div className="hidden justify-end gap-3 border-t border-divider pt-4 md:flex">
            <Button variant="secondary" onClick={() => setOpen(false)}>
              Cancel
            </Button>
            <Button
              onClick={() => {
                setOpen(false)
                toast('Added Checking', () => {})
              }}
            >
              Add account
            </Button>
          </div>
          <Button size="large" className="md:hidden" onClick={() => setOpen(false)}>
            Add account
          </Button>
        </div>
      </Dialog>
    </Section>
  )
}
