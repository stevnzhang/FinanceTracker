import { DayStrip } from '../../design/DayStrip'
import { DueCard } from '../../design/DueCard'
import { Money } from '../../design/Money'
import { LIST_CARD } from '../../design/patterns'
import { useIsDesktop } from '../../design/useIsDesktop'
import { useToday } from '../ledger/useLedger'
import { ItemRow } from './ItemRow'
import { dueLabel } from './dueLabel'
import { TwoWeeksCard } from './TwoWeeksCard'
import { useItemLooks, type Recurring } from './useRecurring'

type TabProps = { data: Recurring; onOpen: (key: string) => void }

/** The coming days, then everything expected within 7 days and after */
export function UpcomingTab({ data, onOpen }: TabProps) {
  const today = useToday()
  const desktop = useIsDesktop()
  const looks = useItemLooks()
  const items = new Map(data.items.map((i) => [i.key, i]))
  const due = (keys: string[]) =>
    keys.map((key) => {
      const item = items.get(key)
      if (!item) return null
      const { icon, kind } = looks.icon(item)
      return (
        <DueCard
          key={key}
          name={item.name}
          icon={item.type === 'Income' ? 'dollar' : item.type === 'CardPayment' ? 'card' : kind === 'transfer' ? 'transfer' : icon}
          kind={kind}
          amount={item.amount}
          onClick={() => onOpen(key)}
        />
      )
    })
  const sections = [
    ['Next 7 days', data.nextSevenDays],
    ['Coming later', data.later],
  ] as const

  return (
    <div className="flex flex-col gap-5">
      {desktop ? (
        <DayStrip today={today} days={data.days.map((d) => ({ date: d.date, due: d.keys.length > 0 && due(d.keys) }))} />
      ) : (
        <TwoWeeksCard data={data} />
      )}
      {sections.map(([title, section]) => (
        <section key={title} className="flex flex-col gap-2">
          <div className="flex items-baseline justify-between gap-3 px-0.5">
            <h2 className="text-heading font-semibold">{title}</h2>
            <span className="text-label text-text-muted">
              {section.count} {section.count === 1 ? 'bill' : 'bills'} · <Money amount={section.total} />
            </span>
          </div>
          {section.entries.length === 0 ? (
            <p className="px-0.5 text-label text-text-muted">Nothing expected</p>
          ) : (
            <div className={LIST_CARD + ' divide-y divide-divider'}>
              {section.entries.map((e) => {
                const item = items.get(e.key)
                if (!item) return null
                return <ItemRow key={e.key} item={item} onOpen={onOpen} detail={dueLabel(e.date, today)} />
              })}
            </div>
          )}
        </section>
      ))}
    </div>
  )
}
