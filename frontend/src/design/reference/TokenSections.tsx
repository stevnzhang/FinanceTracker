import { Icon } from '../Icon'
import { ICON_NAMES } from '../icons'
import { Swatches, Section, Sub, Row } from './parts'

const PRINCIPLES = [
  ['The number first', "Each screen answers one question, and its key figure is the most visible thing on it."],
  ['One primary action per screen', 'Everything else is secondary or tucked away.'],
  ['Keyboard-first on desktop, thumb-first on phone', 'Each gets its own layout, not one layout shrunk to fit.'],
  ['Color carries meaning only', 'Income, overspending, warnings and the selected state get color; everything else is neutral.'],
  ['Calm density', 'Tabular numerals, aligned columns, generous whitespace, no cards inside cards.'],
  ['Speed is UX', 'Optimistic updates, no spinners for local actions, frequent tasks in one or two steps. When ease and looks conflict, ease wins.'],
  ['Accessible', 'AA contrast, visible focus, labelled controls, nothing told by color alone.'],
  ['Intentional, not template', "If something is there only because a library ships it, it goes."],
] as const

const NEUTRALS = [
  ['bg', 'Page background behind cards'],
  ['surface', 'Cards, sidebar, tab bar, sheets, dialogs'],
  ['surface-subtle', 'Chips, tags, small fills, skeletons'],
  ['surface-hover', 'Row hover on desktop'],
  ['segment-track', 'Behind segmented controls and phone tabs'],
  ['border', 'Card borders, bar edges, group rules'],
  ['border-control', 'Inputs, secondary buttons, chips'],
  ['divider', 'Lines between rows inside a card'],
  ['text', 'Body text and amounts'],
  ['text-secondary', 'Nav labels, secondary values'],
  ['text-muted', 'Labels, dates, hints'],
  ['text-faint', 'Placeholders and decoration only'],
  ['chevron', 'Decorative › beside a label'],
] as const

const MEANING = [
  ['accent', 'Primary buttons, selected, links, income'],
  ['accent-strong', 'Text on accent-tint'],
  ['accent-tint', 'Active nav, selected row and chip'],
  ['accent-chart', 'Selected chart bar, progress'],
  ['accent-soft', 'Other bars, disabled primary'],
  ['icon-circle', 'Behind category icons'],
  ['on-accent', 'Text and icons on accent'],
  ['transfer', 'Transfer icon circle'],
  ['transfer-ink', 'Transfer icon and amount'],
  ['warning', 'Archive, sign out, form errors'],
  ['danger', 'Delete, over budget'],
  ['danger-tint', 'Hover on Delete'],
  ['warning-tint', 'Possible duplicate tag'],
  ['chart-usual', 'Usual month line, a donut\'s Other'],
  ['slice-1', 'Donut slice 1, largest first'],
  ['slice-2', 'Donut slice 2, largest first'],
  ['slice-3', 'Donut slice 3, largest first'],
  ['slice-4', 'Donut slice 4, largest first'],
  ['slice-5', 'Donut slice 5, largest first'],
  ['slice-6', 'Donut slice 6, largest first'],
  ['slice-7', 'Donut slice 7, largest first'],
  ['slice-8', 'Donut slice 8, largest first'],
  ['slice-9', 'Donut slice 9, largest first'],
  ['slice-10', 'Donut slice 10, largest first'],
  ['slice-11', 'Donut slice 11, largest first'],
  ['slice-12', 'Donut slice 12, largest first'],
  ['slice-13', 'Donut slice 13, largest first'],
  ['slice-14', 'Donut slice 14, largest first'],
  ['slice-15', 'Donut slice 15, largest first'],
  ['slice-16', 'Donut slice 16, largest first'],
  ['chart-today', 'Usual by today line'],
  ['toast', 'Toast background'],
  ['toast-action', 'Undo in a toast'],
  ['overlay', 'Behind dialogs and sheets'],
] as const

const TYPE = [
  ['hero', '48 / 700', '40 / 700', 'Home headline figure', 'text-hero font-bold'],
  ['figure', '32 / 700', '36 / 700', 'Account balance, big totals', 'text-figure font-bold'],
  ['title', '22 / 600', '24 / 600', 'Page title', 'text-title font-semibold'],
  ['heading', '16 / 600', '16 / 600', 'Section and card titles', 'text-heading font-semibold'],
  ['body', '14 / 400–500', '15 / 400–500', 'Rows, forms, buttons', 'text-body'],
  ['field', '14 / 400', '16 / 400', 'Text typed into boxes', 'text-field'],
  ['label', '13 / 500', '13 / 500', 'Field labels, chips, small links', 'text-label font-medium'],
  ['caption', '12 / 400', '12 / 400', 'Dates, hints, group labels', 'text-caption'],
  ['micro', '11 / 600', '11 / 500', 'Tab labels, badges', 'text-micro font-semibold'],
] as const

// Written out in full so the build keeps each class
const SPACING = [
  [1, 'w-1'], [2, 'w-2'], [3, 'w-3'], [4, 'w-4'], [5, 'w-5'], [6, 'w-6'], [7, 'w-7'],
  [8, 'w-8'], [9, 'w-9'], [10, 'w-10'], [12, 'w-12'], [14, 'w-14'], [18, 'w-18'],
] as const
const RADII = [
  ['sm', '6', 'Menu items, tags, checkbox', 'rounded-sm'],
  ['md', '8', 'Desktop buttons and inputs', 'rounded-md'],
  ['lg', '12', 'Cards, phone inputs and buttons, toasts', 'rounded-lg'],
  ['xl', '16', 'Dialogs, hero cards', 'rounded-xl'],
  ['sheet', '20', 'Top corners of phone sheets', 'rounded-sheet'],
  ['full', '∞', 'Pills, circles', 'rounded-full'],
] as const
const SHADOWS = [
  ['flat', 'The default: borders only', ''],
  ['popover', 'Dropdowns and calendars', 'shadow-popover'],
  ['dialog', 'Dialogs and sheets', 'shadow-dialog'],
  ['fab', 'The phone + button', 'shadow-fab'],
  ['segment', 'The chosen segment', 'shadow-segment'],
  ['lifted', 'A row being dragged', 'shadow-lifted'],
] as const
const SIZES = [
  ['Touch target (phone)', 'At least 44px; rows 52–68px'],
  ['Desktop row', 'About 44px; controls 32–44px'],
  ['Buttons', 'Default 44 / 36 · small 36 / 32 · large 56 / 44 (phone / desktop)'],
  ['Inputs and dropdowns', '52px on phone, 44px on desktop'],
  ['Amount box', '64px on phone, 56px on desktop'],
  ['Checkbox', '18px'],
  ['Switch', '40 × 24px'],
  ['Category icon', '40 in lists · 44 in the icon grid · 46 in pickers · 28 in desktop menus · 32 in desktop table rows'],
  ['Filter chip', '34px pill on desktop'],
  ['Icons', 'Outline, 1.8px stroke, 16–22px'],
  ['Dialog', '480px wide (760px for import and rules), 96px from the top; a bottom sheet on phone'],
  ['Calendar', 'Days 44px on phone, 36px on desktop; panel 304px'],
  ['Sidebar · list pane', '232px (72 collapsed) · 340px'],
  ['Drawer', '420px'],
  ['Phone header · tab bar · + button', '56 · 84 · 52px'],
] as const

export function TokenSections() {
  return (
    <>
      <Section id="principles" title="Principles" note="Every screen and component is checked against these.">
        <ol className="grid gap-x-6 gap-y-3 md:grid-cols-2">
          {PRINCIPLES.map(([name, text], i) => (
            <li key={name} className="flex gap-3">
              <span className="w-4 shrink-0 text-label font-semibold text-accent">{i + 1}</span>
              <span className="flex flex-col gap-0.5">
                <span className="font-semibold">{name}</span>
                <span className="text-caption text-text-muted">{text}</span>
              </span>
            </li>
          ))}
        </ol>
      </Section>

      <Section id="color" title="Color" note="Neutrals for structure; color only where it means something. Light theme only for now.">
        <Sub>Neutrals</Sub>
        <Swatches colors={NEUTRALS} />
        <Sub>Meaning</Sub>
        <Swatches colors={MEANING} />
      </Section>

      <Section id="type" title="Type" note="Inter, sentence case, tabular numerals for every amount. Sizes are desktop / phone.">
        {TYPE.map(([name, desktop, phone, use, cls]) => (
          <div key={name} className="flex flex-col gap-1 border-b border-divider py-2.5 last:border-0 md:flex-row md:items-baseline md:gap-4">
            <span className="flex shrink-0 flex-col md:w-52">
              <code className="text-label font-semibold">{name}</code>
              <span className="text-caption text-text-muted">
                {desktop} · {phone} · {use}
              </span>
            </span>
            <span className={`${cls} min-w-0 truncate`}>Flexible spending $1,981.90</span>
          </div>
        ))}
      </Section>

      <Section id="space" title="Space and shape" note="A fixed 4px scale: p-1 is 4px on every screen. Page padding 28 × 36 on desktop, 16 on phone; cards 18–20 inside, 16–20 apart.">
        <Sub>Spacing steps</Sub>
        <div className="flex flex-col gap-1.5">
          {SPACING.map(([step, cls]) => (
            <div key={step} className="flex items-center gap-3">
              <code className="w-16 shrink-0 text-caption text-text-muted">
                {step} · {step * 4}px
              </code>
              <span className={`h-3 rounded-sm bg-accent-soft ${cls}`} />
            </div>
          ))}
        </div>
        <Sub>Corners</Sub>
        <div className="grid grid-cols-2 gap-4 sm:grid-cols-3 md:grid-cols-6">
          {RADII.map(([name, px, use, cls]) => (
            <div key={name} className="flex flex-col gap-1.5">
              <span className={`h-14 border border-border-control bg-surface-subtle ${cls}`} />
              <code className="text-label font-semibold">
                {name} <span className="font-normal text-text-muted">{px}</span>
              </code>
              <span className="text-caption text-text-muted">{use}</span>
            </div>
          ))}
        </div>
        <Sub>Elevation</Sub>
        <div className="grid grid-cols-2 gap-4 bg-bg p-4 sm:grid-cols-3 md:grid-cols-5">
          {SHADOWS.map(([name, use, cls]) => (
            <div key={name} className={`flex h-20 flex-col justify-end gap-0.5 rounded-lg border border-border bg-surface p-3 ${cls}`}>
              <code className="text-label font-semibold">{name}</code>
              <span className="text-caption text-text-muted">{use}</span>
            </div>
          ))}
        </div>
        <Sub>Motion</Sub>
        <p className="text-body text-text-muted">
          <code>fast</code> 120 ms for hovers and small changes, <code>base</code> 200 ms for sheets and panels. Motion explains a change, never
          decorates; it is turned off when the device asks for reduced motion.
        </p>
      </Section>

      <Section id="sizes" title="Sizes">
        {SIZES.map(([name, value]) => (
          <Row key={name} label={name}>
            {value}
          </Row>
        ))}
      </Section>

      <Section id="icons" title="Icons" note="Outline, 1.8px stroke. Always beside a text label or inside a labelled control.">
        <div className="grid grid-cols-4 gap-3 sm:grid-cols-6 md:grid-cols-9">
          {ICON_NAMES.map((n) => (
            <div key={n} className="flex flex-col items-center gap-1 text-text-secondary">
              <Icon name={n} />
              <code className="text-micro text-text-muted">{n}</code>
            </div>
          ))}
        </div>
      </Section>
    </>
  )
}
