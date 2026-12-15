import { Button } from '../../design/Button'
import { useSignOut } from '../auth/useSession'

// Only sign-in & security for now; the full Settings screen isn't built yet
export function SettingsPage() {
  const signOut = useSignOut()
  const signOutEverywhere = useSignOut(true)

  return (
    <section className="flex flex-col gap-5">
      <h1 className="hidden text-title font-semibold md:block">Settings</h1>
      <div className="rounded-lg border border-border bg-surface p-5 text-text-muted">
        Categories, payees and the other sections are built in M3.
      </div>
      <div className="flex flex-col gap-3 rounded-lg border border-border bg-surface p-5">
        <h2 className="text-heading font-semibold">Sign-in &amp; security</h2>
        <p className="text-text-muted">
          To change your password, run <code className="font-mono text-caption">docker compose exec app reset-password</code> on
          the PC. That also signs out every device.
        </p>
        <div className="flex flex-wrap gap-3">
          <Button variant="secondary" onClick={() => signOut.mutate()} disabled={signOut.isPending}>
            Sign out
          </Button>
          <Button
            variant="secondary"
            className="text-warning"
            onClick={() => signOutEverywhere.mutate()}
            disabled={signOutEverywhere.isPending}
          >
            Sign out on every device
          </Button>
        </div>
      </div>
    </section>
  )
}
