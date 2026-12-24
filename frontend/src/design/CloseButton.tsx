/** The × of a dialog, drawer or panel */
export function CloseButton({ onClick }: { onClick: () => void }) {
  return (
    <button
      type="button"
      aria-label="Close"
      onClick={onClick}
      className="flex size-touch shrink-0 cursor-pointer items-center justify-center rounded-full bg-surface-subtle text-title leading-none text-text-secondary md:size-9 md:rounded-md md:hover:bg-segment-track"
    >
      ×
    </button>
  )
}
