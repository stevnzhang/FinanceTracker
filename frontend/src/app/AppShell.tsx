import { useState } from 'react'
import { Link, NavLink, Outlet, useLocation } from 'react-router'
import { Icon } from '../design/Icon'
import type { IconName } from '../design/icons'
import { NAV_BADGE } from '../design/patterns'
import { ToastHost } from '../design/Toast'
import { useInboxCount } from '../features/inbox/useInbox'
import { QuickAddProvider } from '../features/quick-add/QuickAddProvider'
import { useQuickAdd } from '../features/quick-add/useQuickAdd'
import { Shortcuts } from './Shortcuts'
import { useLiveUpdates } from './useLiveUpdates'

// The four places plus Settings, in the same order on desktop and phone
const PLACES: { path: string; label: string; icon: IconName }[] = [
  { path: '/', label: 'Home', icon: 'home' },
  { path: '/transactions', label: 'Transactions', icon: 'transactions' },
  { path: '/inbox', label: 'Inbox', icon: 'inbox' },
  { path: '/accounts', label: 'Accounts', icon: 'accounts' },
]
const INBOX = '/inbox'
const SETTINGS = { path: '/settings', label: 'Settings', icon: 'settings' as const }
const COLLAPSED_KEY = 'nav-collapsed'

export function AppShell() {
  useLiveUpdates()
  return (
    <QuickAddProvider>
      <div className="min-h-dvh md:flex">
        <Sidebar />
        <div className="flex min-w-0 flex-1 flex-col">
          <PhoneHeader />
          <main className="mx-auto w-full max-w-content flex-1 px-4 pb-tabbar md:px-9 md:py-7 md:pb-7">
            <Outlet />
          </main>
        </div>
        <TabBar />
        <ToastHost />
        <Shortcuts />
      </div>
    </QuickAddProvider>
  )
}

/** Desktop: left sidebar, collapsible to icons, hidden on phones */
function Sidebar() {
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem(COLLAPSED_KEY) === '1')
  const toggle = () => {
    localStorage.setItem(COLLAPSED_KEY, collapsed ? '0' : '1')
    setCollapsed(!collapsed)
  }
  const waiting = useInboxCount().data ?? 0
  const item = ({ isActive }: { isActive: boolean }) =>
    'relative flex h-10 items-center gap-3 rounded-md px-3 no-underline ' +
    (isActive ? 'bg-accent-tint font-semibold text-accent-strong' : 'text-text-secondary hover:bg-surface-hover')

  return (
    <nav
      aria-label="Main"
      className={
        'sticky top-0 hidden h-dvh shrink-0 flex-col gap-1 border-r border-border bg-surface px-3 py-5 md:flex ' +
        (collapsed ? 'w-sidebar-collapsed' : 'w-sidebar')
      }
    >
      <div className="mb-3 flex h-8 items-center px-3 text-heading font-bold">{collapsed ? 'F' : 'Finance'}</div>
      {PLACES.map((p) => (
        <NavLink
          key={p.path}
          to={p.path}
          end={p.path === '/'}
          aria-label={p.path === INBOX && waiting > 0 ? `${p.label}, ${waiting} waiting` : p.label}
          data-tooltip={collapsed ? p.label : undefined}
          className={item}
        >
          <Icon name={p.icon} />
          {!collapsed && <span className={p.path === INBOX && waiting > 0 ? 'flex-1' : ''}>{p.label}</span>}
          {p.path === INBOX && waiting > 0 && <span className={NAV_BADGE + (collapsed ? ' absolute top-0.5 right-1' : '')}>{countText(waiting)}</span>}
        </NavLink>
      ))}
      <NavLink to="/recurring" aria-label="Recurring" data-tooltip={collapsed ? 'Recurring' : undefined} className={item}>
        <Icon name="calendar" />
        {!collapsed && <span>Recurring</span>}
      </NavLink>
      <div className="flex-1" />
      <NavLink to={SETTINGS.path} aria-label={SETTINGS.label} data-tooltip={collapsed ? SETTINGS.label : undefined} className={item}>
        <Icon name={SETTINGS.icon} />
        {!collapsed && <span>{SETTINGS.label}</span>}
      </NavLink>
      <button
        type="button"
        onClick={toggle}
        aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
        className="flex h-10 cursor-pointer items-center gap-3 rounded-md px-3 text-text-muted hover:bg-surface-hover"
      >
        <span aria-hidden="true" className="w-5 text-center">{collapsed ? '»' : '«'}</span>
        {!collapsed && <span>Collapse</span>}
      </button>
    </nav>
  )
}

// Screens with their own phone header, for buttons beside Settings
const OWN_HEADER = ['/', '/transactions']

/** Phone: page title with Settings as a ⚙ at the top right of every tab; inner screens draw their own back link */
function PhoneHeader() {
  const { pathname } = useLocation()
  const current = [...PLACES, SETTINGS].find((p) => p.path === pathname)
  if (!current || OWN_HEADER.includes(pathname)) return null

  return (
    <header className="flex h-header items-center justify-between px-4 md:hidden">
      <h1 className="text-title font-semibold">{current.label}</h1>
      {pathname !== SETTINGS.path && <SettingsLink />}
    </header>
  )
}

/** The round ⚙ at the top right of a phone screen */
export function SettingsLink() {
  return (
    <Link
      to={SETTINGS.path}
      aria-label="Settings"
      className="flex size-touch items-center justify-center rounded-full border border-border-control bg-surface text-text-secondary"
    >
      <Icon name="settings" size={18} />
    </Link>
  )
}

/** The waiting count as the badge shows it */
const countText = (count: number) => (count > 99 ? '99+' : String(count))

/** Phone: Home · Transactions · ( + ) · Inbox · Accounts */
function TabBar() {
  const tab = ({ isActive }: { isActive: boolean }) =>
    'flex h-12 flex-col items-center justify-center gap-0.5 text-micro no-underline ' +
    (isActive ? 'font-semibold text-accent' : 'text-text-muted')
  const [first, second, ...rest] = PLACES
  const quickAdd = useQuickAdd()
  const waiting = useInboxCount().data ?? 0

  const link = (p: (typeof PLACES)[number]) => (
    <NavLink
      key={p.path}
      to={p.path}
      end={p.path === '/'}
      aria-label={p.path === INBOX && waiting > 0 ? `${p.label}, ${waiting} waiting` : undefined}
      className={(state) => 'relative ' + tab(state)}
    >
      <Icon name={p.icon} size={22} />
      {p.label}
      {p.path === INBOX && waiting > 0 && <span className={NAV_BADGE + ' absolute top-0 right-3'}>{countText(waiting)}</span>}
    </NavLink>
  )

  return (
    <nav
      aria-label="Main"
      className="fixed inset-x-0 bottom-0 grid h-tabbar grid-cols-5 items-start border-t border-border bg-surface pt-2 md:hidden"
    >
      {link(first)}
      {link(second)}
      <div className="flex justify-center">
        <button
          type="button"
          aria-label="Add transaction"
          onClick={quickAdd}
          className="-mt-1.5 flex size-fab cursor-pointer items-center justify-center rounded-full bg-accent text-on-accent shadow-fab"
        >
          <Icon name="plus" size={22} />
        </button>
      </div>
      {rest.map(link)}
    </nav>
  )
}
