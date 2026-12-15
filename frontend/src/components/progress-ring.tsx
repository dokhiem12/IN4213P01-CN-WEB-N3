import type { ReactNode } from "react";

export function progressPercent(value: number, total: number) {
  if (total <= 0) return 0;
  return value >= total ? 100 : Math.min(99, Math.round(value / total * 100));
}

export function ProgressRing({ value, total, children }: {
  value: number;
  total: number | null;
  children: ReactNode;
}) {
  const progress = total && total > 0 ? progressPercent(value, total) : null;
  return (
    <div className="progress-summary">
      {progress !== null && (
        <div className="progress-ring" aria-hidden="true">
          <svg viewBox="0 0 100 100">
            <circle cx="50" cy="50" r="44" stroke="var(--surface-muted)" />
            <circle cx="50" cy="50" r="44" stroke="var(--accent)" pathLength="100"
              strokeDasharray={progress + " 100"} strokeLinecap={progress ? "round" : "butt"} />
          </svg>
          {progress}%
        </div>
      )}
      <div>{children}</div>
    </div>
  );
}
