// Stand-in for screens that aren't built yet
export function PlaceholderPage({ title, milestone }: { title: string; milestone: string }) {
  return (
    <section className="flex flex-col gap-5">
      <h1 className="hidden text-title font-semibold md:block">{title}</h1>
      <div className="rounded-lg border border-border bg-surface p-5 text-text-muted">
        {title} is built in {milestone}.
      </div>
    </section>
  )
}
