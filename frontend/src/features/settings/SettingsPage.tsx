import { useEffect, type ComponentType } from 'react'
import { Link, useParams } from 'react-router'
import { CategoryIcon } from '../../design/CategoryIcon'
import { Icon } from '../../design/Icon'
import type { IconName } from '../../design/icons'
import { LIST_CARD } from '../../design/patterns'
import { useIsDesktop } from '../../design/useIsDesktop'
import { BanksSection } from './BanksSection'
import { CategoriesSection } from './CategoriesSection'
import { DataSection } from './DataSection'
import { GeneralSection } from './GeneralSection'
import { PayeesSection } from './PayeesSection'
import { RulesSection } from './RulesSection'
import { SecuritySection } from './SecuritySection'
import { ShortcutsSection } from './ShortcutsSection'
import { TagsSection } from './TagsSection'

type Section = { id: string; title: string; hint: string; icon: IconName; description?: string; Body: ComponentType; desktopOnly?: boolean }

// In list order; each section's rows come from its own file
const SECTIONS: Section[] = [
  {
    id: 'categories',
    title: 'Categories',
    hint: 'Add, rename, archive or merge',
    icon: 'all',
    description: 'Fixed costs, like rent, are shown apart from flexible spending on Home.',
    Body: CategoriesSection,
  },
  {
    id: 'payees',
    title: 'Payees & auto-categorize',
    hint: 'Bank names and usual categories',
    icon: 'person',
    description:
      'When a bank description matches, the payee and its usual category are filled in for you. Fixing a category in the Inbox updates this list.',
    Body: PayeesSection,
  },
  {
    id: 'rules',
    title: 'Rules',
    hint: 'File charges like one you picked',
    icon: 'filter',
    Body: RulesSection,
  },
  {
    id: 'tags',
    title: 'Tags',
    hint: 'Add, rename, recolor',
    icon: 'tag',
    Body: TagsSection,
  },
  {
    id: 'banks',
    title: 'Bank connections',
    hint: 'Sync through Plaid',
    icon: 'bank',
    Body: BanksSection,
  },
  {
    id: 'data',
    title: 'Data & backups',
    hint: 'Export, daily backups',
    icon: 'database',
    description: 'Your data lives on your PC. Backups are encrypted before they are saved.',
    Body: DataSection,
  },
  {
    id: 'security',
    title: 'Sign-in & security',
    hint: 'Sign out of your devices',
    icon: 'lock',
    description: 'The app is only reachable from devices on your Tailscale network, and then only with your password. To change it, see Sign-in in the README.',
    Body: SecuritySection,
  },
  {
    id: 'general',
    title: 'General',
    hint: 'Time zone, currency',
    icon: 'settings',
    Body: GeneralSection,
  },
  {
    id: 'shortcuts',
    title: 'Keyboard shortcuts',
    hint: 'Also opens with ?',
    icon: 'keyboard',
    description: 'For a computer keyboard. Press ? anywhere to see this list.',
    Body: ShortcutsSection,
    desktopOnly: true,
  },
]

// Phones have no keyboard shortcuts
const PHONE_SECTIONS = SECTIONS.filter((s) => !s.desktopOnly)

/** Desktop: the section list beside the open section, Categories at first; phone: the list, then one section on its own screen */
export function SettingsPage() {
  const { section } = useParams()
  const desktop = useIsDesktop()
  const open = (desktop ? SECTIONS : PHONE_SECTIONS).find((s) => s.id === section)

  if (desktop) return <DesktopSettings section={open ?? SECTIONS[0]} />
  return open ? <PhoneSection section={open} /> : <PhoneSectionList />
}

function DesktopSettings({ section: { id, title, description, Body } }: { section: Section }) {
  // A section opened from far down a long one starts at its top
  useEffect(() => {
    window.scrollTo(0, 0)
  }, [id])

  return (
    <div className="flex flex-col gap-4.5">
      <h1 className="text-title font-semibold">Settings</h1>
      <div className="grid grid-cols-[250px_minmax(0,1fr)] items-start gap-5">
        <nav aria-label="Settings sections" className="sticky top-5 flex flex-col rounded-lg border border-border bg-surface p-1.5">
          {SECTIONS.map((s) => (
            <Link
              key={s.id}
              to={`/settings/${s.id}`}
              aria-current={s.id === id ? 'page' : undefined}
              className={
                'flex min-h-14 items-center gap-3 rounded-md px-3 py-2 text-text no-underline ' +
                (s.id === id ? 'bg-accent-tint' : 'hover:bg-surface-hover')
              }
            >
              <span aria-hidden="true" className="flex text-accent">
                <Icon name={s.icon} size={18} />
              </span>
              <span className="flex flex-col gap-px">
                <span className="text-body font-medium">{s.title}</span>
                <span className="text-caption text-text-muted">{s.hint}</span>
              </span>
            </Link>
          ))}
        </nav>
        <section aria-labelledby="section-title" className="flex flex-col gap-3.5 rounded-lg border border-border bg-surface p-5">
          <div className="flex flex-col gap-1">
            <h2 id="section-title" className="text-heading font-semibold">
              {title}
            </h2>
            {description && <p className="max-w-160 text-label text-text-muted">{description}</p>}
          </div>
          <div className="flex flex-col">
            <Body />
          </div>
        </section>
      </div>
    </div>
  )
}

function PhoneSectionList() {
  return (
    <nav aria-label="Settings sections" className={LIST_CARD + ' mt-3'}>
      {PHONE_SECTIONS.map((s) => (
        <Link
          key={s.id}
          to={`/settings/${s.id}`}
          className="flex min-h-15 items-center gap-3 border-b border-divider px-3.5 py-2 text-text no-underline last:border-0"
        >
          <CategoryIcon icon={s.icon} />
          <span className="flex min-w-0 flex-1 flex-col gap-0.5">
            <span className="text-body font-medium">{s.title}</span>
            <span className="truncate text-caption text-text-muted">{s.hint}</span>
          </span>
          <span aria-hidden="true" className="text-title text-chevron">
            ›
          </span>
        </Link>
      ))}
    </nav>
  )
}

function PhoneSection({ section: { title, description, Body } }: { section: Section }) {
  return (
    <section aria-label={title} className="flex flex-col gap-3 pb-4">
      <Link to="/settings" className="flex h-header items-center text-body font-medium text-accent no-underline">
        ‹ Settings
      </Link>
      <h1 className="text-title font-semibold">{title}</h1>
      <div className={LIST_CARD}>
        <Body />
      </div>
      {description && <p className="px-1 text-label text-text-muted">{description}</p>}
    </section>
  )
}
