/** Keys are left alone while you type, while a dialog or menu is open, or with Ctrl, Cmd or Alt held */
export function ignoresShortcut(e: KeyboardEvent): boolean {
  if (e.ctrlKey || e.metaKey || e.altKey) return true
  const target = e.target as HTMLElement
  return !!(target.closest('input, textarea, select, [contenteditable="true"]') || document.querySelector('dialog[open], :popover-open:not([role=tooltip])'))
}

/** Where G then a letter goes */
export const GO_TO: Record<string, string> = { h: '/', t: '/transactions', p: '/spending', b: '/budget', r: '/recurring', i: '/inbox', a: '/accounts', s: '/settings' }

/** How long after G the second key still counts */
export const SECOND_KEY_MS = 1500
