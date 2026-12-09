export function LoadingSkeleton({ label = 'Loading' }: { label?: string }) { return <div className="container section" role="status" aria-live="polite"><p className="muted">{label}…</p></div>; }
