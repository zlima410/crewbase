import { cn } from "../../lib/utils";

/** Three staggered boards: a hardwood plank pattern as the app's mark. */
export function BrandMark({ className }: { className?: string }) {
  return (
    <span className={cn("inline-flex items-center gap-2 font-semibold tracking-tight", className)}>
      <svg viewBox="0 0 24 24" className="text-primary size-6" aria-hidden>
        <rect x="2" y="4" width="13" height="4.5" rx="1" fill="currentColor" />
        <rect x="9" y="9.75" width="13" height="4.5" rx="1" fill="currentColor" opacity="0.75" />
        <rect x="4" y="15.5" width="13" height="4.5" rx="1" fill="currentColor" opacity="0.5" />
      </svg>
      Crewbase
    </span>
  );
}
