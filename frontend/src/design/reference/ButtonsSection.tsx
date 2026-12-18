import { Button } from '../Button'
import { Section, Sub, Row } from './parts'

export function ButtonsSection() {
  return (
    <Section
      id="buttons"
      title="Buttons"
      note="Every button is a Button. One primary per screen; warning for archive and sign out, danger for delete. Hover and focus are live."
    >
      <div className="flex flex-col">
        {(
          [
            ['primary', 'Save', 'The one main action'],
            ['secondary', 'Cancel', 'Everything else'],
            ['quiet', 'All categories ›', 'Links and small actions'],
            ['warning', 'Archive', 'Archive, sign out'],
            ['danger', 'Delete', 'Delete (undo by toast)'],
            ['attention', 'Choose category', 'A choice still missing'],
          ] as const
        ).map(([variant, label, use]) => (
          <div key={variant} className="flex flex-col gap-2 border-b border-divider py-3 last:border-0 md:flex-row md:items-center md:gap-4">
            <span className="flex flex-col md:w-40 md:shrink-0">
              <code className="text-label font-semibold">{variant}</code>
              <span className="text-caption text-text-muted">{use}</span>
            </span>
            <span className="flex flex-wrap items-center gap-3">
              <Button variant={variant}>{label}</Button>
              <Button variant={variant} size="small">
                {label}
              </Button>
              <Button variant={variant} disabled>
                {label}
              </Button>
            </span>
          </div>
        ))}
      </div>
      <Sub>Sizes</Sub>
      <Row label="default · 44 / 36">Forms and page headers</Row>
      <Row label="small · 36 / 32">Actions inside a settings or list row; the tap area stays 44px</Row>
      <Row label="large · 56 / 44">The full-width main action at the bottom of a phone sheet or the sign-in card</Row>
      <div className="max-w-90 pt-2">
        <Button size="large">Save −$6.50</Button>
      </div>
    </Section>
  )
}
