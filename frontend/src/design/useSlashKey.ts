import { useEffect } from 'react'
import { ignoresShortcut } from '../app/keys'

/** The / key jumps to a search box, selecting what's in it */
export function useSlashKey(id: string) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== '/' || ignoresShortcut(e)) return
      const box = document.getElementById(id) as HTMLInputElement | null
      if (!box) return
      e.preventDefault()
      box.focus()
      box.select()
    }
    document.addEventListener('keydown', onKey)
    return () => document.removeEventListener('keydown', onKey)
  }, [id])
}
