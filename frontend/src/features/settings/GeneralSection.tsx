import { SETTINGS_ROW } from '../../design/patterns'
import { useSession } from '../auth/useSession'

/** A zone's name as people say it, such as "Pacific Time" */
const zoneName = (zone: string) =>
  new Intl.DateTimeFormat('en-US', { timeZone: zone, timeZoneName: 'longGeneric' })
    .formatToParts(new Date())
    .find((p) => p.type === 'timeZoneName')?.value ?? zone

export function GeneralSection() {
  const zone = useSession().data?.timeZone

  return (
    <>
      <div className={SETTINGS_ROW}>
        <span className="text-text-muted">Time zone</span>
        {zone && <span className="text-right">{zoneName(zone)}</span>}
      </div>
      <div className={SETTINGS_ROW}>
        <span className="text-text-muted">Currency</span>
        <span>US dollar (USD)</span>
      </div>
    </>
  )
}
