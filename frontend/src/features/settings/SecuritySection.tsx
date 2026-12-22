import { Button } from '../../design/Button'
import { SETTINGS_ROW } from '../../design/patterns'
import { useSignOut } from '../auth/useSession'

export function SecuritySection() {
  const signOut = useSignOut()
  const signOutEverywhere = useSignOut(true)

  return (
    <>
      <div className={SETTINGS_ROW}>
        <span className="text-text-muted">This device</span>
        <Button variant="warning" size="small" onClick={() => signOut.mutate()} disabled={signOut.isPending}>
          Sign out
        </Button>
      </div>
      <div className={SETTINGS_ROW}>
        <span className="text-text-muted">Every device</span>
        <Button
          variant="warning"
          size="small"
          onClick={() => signOutEverywhere.mutate()}
          disabled={signOutEverywhere.isPending}
        >
          Sign out everywhere
        </Button>
      </div>
    </>
  )
}
