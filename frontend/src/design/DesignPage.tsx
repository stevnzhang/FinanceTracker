import { useQuery } from '@tanstack/react-query'
import { api } from '../app/apiClient'
import { ButtonsSection } from './reference/ButtonsSection'
import { CategoriesSection } from './reference/CategoriesSection'
import { ChoicesSection } from './reference/ChoicesSection'
import { DialogsSection } from './reference/DialogsSection'
import { FiguresSection } from './reference/FiguresSection'
import { FeedbackSection } from './reference/FeedbackSection'
import { MoneySection } from './reference/MoneySection'
import { PatternsSection } from './reference/PatternsSection'
import { TextBoxesSection } from './reference/TextBoxesSection'
import { TokenSections } from './reference/TokenSections'
import { WritingSection } from './reference/WritingSection'
import { ToastHost } from './Toast'

// Hidden reference at /design: every token, component and pattern the screens are built from; sample amounts are made up

const SECTIONS = [
  ['principles', 'Principles'],
  ['color', 'Color'],
  ['type', 'Type'],
  ['space', 'Space and shape'],
  ['sizes', 'Sizes'],
  ['icons', 'Icons'],
  ['buttons', 'Buttons'],
  ['text-boxes', 'Text boxes'],
  ['choices', 'Choices'],
  ['categories', 'Categories'],
  ['money', 'Money and dates'],
  ['figures', 'Figures and charts'],
  ['dialogs', 'Dialogs and toasts'],
  ['feedback', 'Loading, empty, errors'],
  ['patterns', 'Patterns'],
  ['writing', 'Writing'],
] as const

export function DesignPage() {
  const health = useQuery({
    queryKey: ['health'],
    queryFn: async () => (await api.GET('/api/health')).data?.status ?? 'unavailable',
  })

  return (
    <main className="mx-auto flex max-w-content flex-col gap-5 p-4 md:px-9 md:py-7">
      <header className="flex flex-col gap-2">
        <div className="flex items-baseline justify-between gap-4">
          <h1 className="text-title font-semibold">Design system</h1>
          <span className="text-caption text-text-muted">
            API: {health.isPending ? 'checking…' : health.isError ? 'unreachable' : health.data}
          </span>
        </div>
        <p className="max-w-150 text-body text-text-muted">
          Every screen is built from what is on this page and nothing else. If a screen needs something new, it is added here first.
        </p>
        <nav aria-label="Sections" className="flex flex-wrap gap-x-4 gap-y-1 pt-1">
          {SECTIONS.map(([id, label]) => (
            <a key={id} href={`#${id}`} className="text-label text-accent">
              {label}
            </a>
          ))}
        </nav>
      </header>

      <TokenSections />
      <ButtonsSection />
      <TextBoxesSection />
      <ChoicesSection />
      <CategoriesSection />
      <MoneySection />
      <FiguresSection />
      <DialogsSection />
      <FeedbackSection />
      <PatternsSection />
      <WritingSection />
      <ToastHost />
    </main>
  )
}
