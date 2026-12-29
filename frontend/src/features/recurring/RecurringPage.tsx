import { useLayoutEffect, useRef } from 'react'
import { Link, useSearchParams } from 'react-router'
import { EmptyCard } from '../../design/EmptyCard'
import { LoadError } from '../../design/LoadError'
import { Skeleton } from '../../design/Skeleton'
import { Tabs } from '../../design/Tabs'
import { useIsDesktop } from '../../design/useIsDesktop'
import { AllTab } from './AllTab'
import { CalendarTab } from './CalendarTab'
import { InactiveList } from './InactiveList'
import { ItemScreen } from './ItemScreen'
import { UpcomingTab } from './UpcomingTab'
import { useRecurring } from './useRecurring'

const TABS = [
  { value: 'upcoming', label: 'Upcoming' },
  { value: 'all', label: 'All' },
  { value: 'calendar', label: 'Calendar' },
] as const

/** Repeating charges found in the transactions, and what is coming */
export function RecurringPage() {
  const recurring = useRecurring()
  const [params, setParams] = useSearchParams()
  const tab = TABS.find((t) => t.value === params.get('tab'))?.value ?? 'upcoming'
  const open = params.get('item')
  const scrolled = useRef(0)
  const show = (key: string | null) => {
    if (key) scrolled.current = window.scrollY
    setParams((was) => {
      const next = new URLSearchParams(was)
      if (key) next.set('item', key)
      else next.delete('item')
      return next
    }, { replace: !key })
  }
  // An item starts at its top, and the list comes back where it was left
  useLayoutEffect(() => {
    window.scrollTo(0, open ? 0 : scrolled.current)
  }, [open])
  const data = recurring.data
  // On the phone these are screens of their own, the calendar opened from Upcoming and the inactive items from All
  const desktop = useIsDesktop()
  const screen = desktop ? null : params.get('tab') === 'inactive' ? 'Inactive' : tab === 'calendar' ? 'Calendar' : null
  const Panel = { upcoming: UpcomingTab, all: AllTab, calendar: CalendarTab }[tab]
  const item = data?.items.find((i) => i.key === open)

  return (
    <>
      {item && <ItemScreen key={item.key} item={item} onBack={() => show(null)} />}
      {/* Only hidden, so the search, sort and opened lists are still there on the way back */}
      <div hidden={!!item} className="mx-auto flex w-full max-w-3xl flex-col gap-3 pb-4 md:max-w-none md:gap-5">
        {screen && (
          <header className="flex h-header items-center">
            <Link to={screen === 'Inactive' ? '/recurring?tab=all' : '/recurring'} className="flex min-h-11 items-center text-body font-medium text-accent no-underline">
              ‹ Recurring
            </Link>
          </header>
        )}
        <h1 className={'text-title font-semibold ' + (screen ? '' : 'flex h-header items-center md:h-auto')}>{screen ?? 'Recurring'}</h1>
        {recurring.isError && !data ? (
          <LoadError busy={recurring.isFetching} onRetry={() => void recurring.refetch()} />
        ) : !data ? (
          <div className="flex flex-col gap-3">
            <Skeleton className="h-24 w-full rounded-lg" />
            <Skeleton className="h-40 w-full rounded-lg" />
          </div>
        ) : data.items.length === 0 && data.hidden.length === 0 ? (
          <EmptyCard text="Nothing recurring found yet" />
        ) : (
          <>
            {!screen && (
              <Tabs
                label="Recurring views"
                tabs={TABS.filter((t) => desktop || t.value !== 'calendar')}
                value={tab}
                onChange={(next) => setParams(next === 'upcoming' ? {} : { tab: next }, { replace: true })}
              />
            )}
            {screen === 'Inactive' ? <InactiveList items={data.items.filter((i) => i.inactive)} onOpen={show} /> : <Panel data={data} onOpen={show} />}
          </>
        )}
      </div>
    </>
  )
}
