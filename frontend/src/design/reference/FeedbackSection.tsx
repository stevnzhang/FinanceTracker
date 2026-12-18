import { Button } from '../Button'
import { Field, Input } from '../Input'
import { LoadError } from '../LoadError'
import { Skeleton, SkeletonRow } from '../Skeleton'
import { Section, Labelled } from './parts'
import { useState } from 'react'

export function FeedbackSection() {
  const [busy, setBusy] = useState(false)
  const retry = () => {
    setBusy(true)
    setTimeout(() => setBusy(false), 1200)
  }

  return (
    <Section
      id="feedback"
      title="Loading, empty, errors"
      note="Skeletons in the shape of what is coming, never a spinner or a blank screen. A section that fails says so and offers Try again for just that section. Errors never lose what was typed."
    >
      <div className="grid gap-5 md:grid-cols-2">
        <Labelled label="Loading · Skeleton and SkeletonRow" stretch>
          <div className="flex flex-col gap-2 rounded-lg border border-border">
            <div className="flex flex-col gap-2 p-4 pb-0">
              <Skeleton className="h-3.5 w-28" />
              <Skeleton className="h-8 w-40" />
            </div>
            <SkeletonRow />
            <SkeletonRow />
          </div>
        </Labelled>
        <Labelled label="Failed to load · LoadError" stretch>
          <div className="rounded-lg border border-border p-4">
            <LoadError busy={busy} onRetry={retry} />
          </div>
        </Labelled>
        <Labelled label="Empty · what this is for, plus one action" stretch>
          <div className="flex flex-col items-start gap-3 rounded-lg border border-border p-5">
            <span className="text-heading font-semibold">No transactions yet</span>
            <span className="text-body text-text-muted">Everything you spend and receive shows up here.</span>
            <Button>Add transaction</Button>
          </div>
        </Labelled>
        <Labelled label="Form error · under the field, in warning" stretch>
          <div className="flex flex-col gap-2 rounded-lg border border-border p-4">
            <Field label="Last 4 digits" error="Use exactly 4 digits">
              <Input defaultValue="44" aria-invalid />
            </Field>
            <p role="alert" className="text-caption text-warning">
              Couldn't save. Your entry is still here.
            </p>
          </div>
        </Labelled>
      </div>
    </Section>
  )
}
