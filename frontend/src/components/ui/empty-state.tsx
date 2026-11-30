import type { ReactNode } from "react";
import type { LucideIcon } from "lucide-react";

export function EmptyState({ icon: Icon, children }: { icon: LucideIcon; children: ReactNode }) {
  return (
    <div className="card empty-state">
      <Icon size={24} strokeWidth={1.6} aria-hidden="true" />
      <p>{children}</p>
    </div>
  );
}
