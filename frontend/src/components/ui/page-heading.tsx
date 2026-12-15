import type { ReactNode } from "react";
import type { LucideIcon } from "lucide-react";

export function PageHeading({
  title,
  description,
  icon: Icon,
  actions,
  className,
}: {
  title: string;
  description?: ReactNode;
  icon: LucideIcon;
  actions?: ReactNode;
  className?: string;
}) {
  return (
    <header className={className ? "page-heading " + className : "page-heading"}>
      <div className="page-heading-title">
        <span className="page-heading-icon" aria-hidden="true"><Icon size={22} strokeWidth={1.75} /></span>
        <div>
          <h1>{title}</h1>
          {description && <p>{description}</p>}
        </div>
      </div>
      {actions && <div className="row page-heading-actions">{actions}</div>}
    </header>
  );
}
