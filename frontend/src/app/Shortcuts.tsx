import { useEffect } from 'react'
import { useNavigate } from 'react-router'
import { useIsDesktop } from '../design/useIsDesktop'
import { useQuickAdd } from '../features/quick-add/useQuickAdd'
import { GO_TO, ignoresShortcut, SECOND_KEY_MS } from './keys'

/** The app-wide keys: N opens Quick add, ? the list of keys, G then a letter goes to a place */
export function Shortcuts() {
  const navigate = useNavigate()
  const quickAdd = useQuickAdd()
  const desktop = useIsDesktop()

  useEffect(() => {
    if (!desktop) return
    let pressedG = -Infinity
    const onKey = (e: KeyboardEvent) => {
      if (ignoresShortcut(e)) return
      const key = e.key.toLowerCase()
      const afterG = e.timeStamp - pressedG < SECOND_KEY_MS
      pressedG = -Infinity
      if (afterG && key in GO_TO) {
        e.preventDefault()
        void navigate(GO_TO[key])
      } else if (key === 'g') pressedG = e.timeStamp
      else if (key === 'n') {
        e.preventDefault()
        quickAdd()
      } else if (e.key === '?') {
        e.preventDefault()
        void navigate('/settings/shortcuts')
      }
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [navigate, quickAdd, desktop])

  return null
}
