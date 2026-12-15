import { useEffect, useState, type FormEvent, type KeyboardEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { api } from '../../app/apiClient'
import { useRefreshSession, useSession } from './useSession'

// Sign-in screen, desktop and phone layouts
export function LoginPage() {
  const session = useSession()
  const refreshSession = useRefreshSession()
  const navigate = useNavigate()
  const from = (useLocation().state as { from?: string } | null)?.from ?? '/'

  const [password, setPassword] = useState('')
  const [show, setShow] = useState(false)
  const [keepSignedIn, setKeepSignedIn] = useState(true)
  const [capsLock, setCapsLock] = useState(false)
  const [error, setError] = useState('')
  const [pausedUntil, setPausedUntil] = useState<number | null>(null)
  const [forgotOpen, setForgotOpen] = useState(false)
  const [busy, setBusy] = useState(false)

  // Re-render each minute while paused so the countdown updates
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (pausedUntil === null) return
    const timer = setInterval(() => setNow(Date.now()), 15_000)
    return () => clearInterval(timer)
  }, [pausedUntil])

  if (session.data?.signedIn) return <Navigate to={from} replace />

  const paused = pausedUntil !== null && now < pausedUntil
  const noPassword = session.data?.passwordSet === false
  const ready = password.length > 0 && !paused && !busy

  async function submit(e: FormEvent) {
    e.preventDefault()
    if (!ready) return
    setBusy(true)
    const { error: problem, response } = await api.POST('/api/auth/sign-in', { body: { password, keepSignedIn } })
    setBusy(false)

    if (response.ok) {
      await refreshSession()
      navigate(from, { replace: true })
      return
    }
    setPassword('')
    if (problem?.code === 'wrong-password') {
      const left = problem.triesLeft ?? 0
      setError(`That password isn't right. ${left} ${left === 1 ? 'try' : 'tries'} left before a 15-minute pause.`)
    } else if (problem?.code === 'paused') {
      const t = Date.now()
      setNow(t)
      setPausedUntil(t + (problem.retryAfterSeconds ?? 900) * 1000)
      setError('')
    } else if (problem?.code === 'no-password') {
      await refreshSession()
    } else {
      setError("Couldn't sign in. Check that the PC is on, then try again.")
    }
  }

  const minutesLeft = pausedUntil ? Math.max(1, Math.ceil((pausedUntil - now) / 60000)) : 0
  const message = paused
    ? `Too many tries. Sign-in is paused for ${minutesLeft} ${minutesLeft === 1 ? 'minute' : 'minutes'}.`
    : error || (capsLock ? 'Caps Lock is on.' : '')
  const warn = paused || !!error || capsLock

  const onKey = (e: KeyboardEvent<HTMLInputElement>) => setCapsLock(e.getModifierState('CapsLock'))

  return (
    <main className="flex min-h-dvh flex-col items-center justify-center gap-4.5 p-4">
      <div className="w-full max-w-100 rounded-xl border border-border bg-surface p-6 md:p-8">
        <form onSubmit={submit} className="flex flex-col gap-4.5" noValidate>
          <div className="flex flex-col items-start gap-3.5">
            <span aria-hidden="true" className="flex size-11 items-center justify-center rounded-lg bg-accent text-on-accent">
              <svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
                <path d="M4 19V9M10 19V5M16 19v-7M22 19H2" />
              </svg>
            </span>
            <div className="flex flex-col gap-1">
              <h1 className="text-title font-semibold">Welcome back</h1>
              <span className="text-text-muted">Enter your password to open Finance.</span>
            </div>
          </div>

          {noPassword ? (
            <SetPasswordHelp intro="No password has been set yet. On the PC that runs Finance, open a terminal and run:" />
          ) : (
            <>
              <div className="flex flex-col gap-1.5">
                <label htmlFor="password" className="text-label font-medium text-text-secondary">
                  Password
                </label>
                <div className="relative flex">
                  <input
                    id="password"
                    type={show ? 'text' : 'password'}
                    autoComplete="current-password"
                    autoFocus
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    onKeyDown={onKey}
                    onKeyUp={onKey}
                    disabled={paused}
                    aria-invalid={!!error}
                    aria-describedby="password-message"
                    className={
                      'h-11.5 flex-1 rounded-lg bg-surface pr-16 pl-3.5 text-heading font-normal outline-none md:text-body disabled:bg-surface-subtle ' +
                      (error ? 'border-2 border-warning' : 'border border-border-control focus:border-accent')
                    }
                  />
                  <button
                    type="button"
                    onClick={() => setShow(!show)}
                    aria-label={`${show ? 'Hide' : 'Show'} password`}
                    className="absolute top-1 right-1 h-9.5 cursor-pointer px-2.5 text-label font-medium text-accent"
                  >
                    {show ? 'Hide' : 'Show'}
                  </button>
                </div>
                <span id="password-message" role="status" className={'min-h-4.5 text-label ' + (warn ? 'text-warning' : '')}>
                  {message}
                </span>
              </div>

              <button
                type="button"
                role="checkbox"
                aria-checked={keepSignedIn}
                onClick={() => setKeepSignedIn(!keepSignedIn)}
                className="flex cursor-pointer items-start gap-2.5 text-left"
              >
                <span
                  aria-hidden="true"
                  className={
                    'flex size-5.5 shrink-0 items-center justify-center rounded-sm text-on-accent ' +
                    (keepSignedIn ? 'bg-accent' : 'border-2 border-chevron bg-surface')
                  }
                >
                  {keepSignedIn ? '✓' : ''}
                </span>
                <span className="flex flex-col gap-0.5">
                  <span className="font-medium">Keep me signed in on this device</span>
                  <span className="text-caption text-text-muted">For 90 days. Turn off on a device you share.</span>
                </span>
              </button>

              <button
                type="submit"
                disabled={!ready}
                className="h-11.5 cursor-pointer rounded-lg bg-accent text-body font-semibold text-on-accent hover:bg-accent-strong disabled:cursor-default disabled:bg-accent-soft"
              >
                {paused ? `Try again in ${minutesLeft} ${minutesLeft === 1 ? 'minute' : 'minutes'}` : busy ? 'Signing in…' : 'Sign in'}
              </button>

              <button
                type="button"
                onClick={() => setForgotOpen(!forgotOpen)}
                aria-expanded={forgotOpen}
                className="h-10 cursor-pointer self-center text-accent"
              >
                Forgot your password?
              </button>
              {forgotOpen && (
                <SetPasswordHelp intro="There's no email reset: only you can reset it, from the PC that runs Finance. Open a terminal there and run:" />
              )}
            </>
          )}
        </form>
      </div>
      <span className="text-center text-caption text-text-faint">Only reachable from your devices on Tailscale.</span>
    </main>
  )
}

function SetPasswordHelp({ intro }: { intro: string }) {
  return (
    <div className="flex flex-col gap-1.5 rounded-lg bg-bg px-3.5 py-3 text-label text-text-secondary">
      <span>{intro}</span>
      <code className="rounded-sm border border-border bg-surface px-2 py-1.5 font-mono text-caption">
        docker compose exec app reset-password
      </code>
    </div>
  )
}
