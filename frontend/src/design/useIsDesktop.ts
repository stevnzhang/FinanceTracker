import { useSyncExternalStore } from 'react'

// The md breakpoint, where desktop layouts start; built once rather than on every render
const desktop = matchMedia('(min-width: 48rem)')

/** True on desktop widths, for parts that differ in behavior and not only in style */
export function useIsDesktop() {
  return useSyncExternalStore(subscribe, () => desktop.matches)
}

function subscribe(onChange: () => void) {
  desktop.addEventListener('change', onChange)
  return () => desktop.removeEventListener('change', onChange)
}
