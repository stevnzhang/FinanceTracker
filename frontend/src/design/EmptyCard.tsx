import type { ReactNode } from 'react'

type EmptyCardProps = {
  /** A few words, such as "No transactions yet" */
  text: string
  /** The one primary button that fills the page, if this screen has one */
  children?: ReactNode
}

/** All a page shows while it has nothing: a few words and the next step */
export function EmptyCard({ text, children }: EmptyCardProps) {
  return (
    <section className="flex flex-col items-center gap-4 rounded-xl border border-border bg-surface px-6 py-12 text-center">
      <p className="text-body text-text-muted">{text}</p>
      {children}
    </section>
  )
}
