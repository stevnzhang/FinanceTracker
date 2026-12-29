import { Link } from 'react-router'
import { CategoryIcon } from '../design/CategoryIcon'
import { LIST_CARD, NAV_BADGE } from '../design/patterns'
import { useInboxCount } from '../features/inbox/useInbox'
import { countText, INBOX_PATH, MORE_ROWS } from './places'

/** Phone: the places that have no tab of their own */
export function MorePage() {
  const waiting = useInboxCount().data ?? 0

  return (
    <nav aria-label="More places" className={LIST_CARD + ' mt-3'}>
      {MORE_ROWS.map((p) => (
        <Link key={p.path} to={p.path} className="flex min-h-15 items-center gap-3 border-b border-divider px-3.5 py-2 text-text no-underline last:border-0">
          <CategoryIcon icon={p.icon} />
          <span className="flex-1 text-body font-medium">{p.label}</span>
          {p.path === INBOX_PATH && waiting > 0 && <span className={NAV_BADGE}>{countText(waiting)}</span>}
          <span aria-hidden="true" className="text-title text-chevron">
            ›
          </span>
        </Link>
      ))}
    </nav>
  )
}
