import Link from "next/link";
import { ArrowLeft } from "lucide-react";

export function BackLink({ href, children }: { href: string; children: string }) {
  return (
    <Link className="btn back-link" href={href}>
      <span className="back-link-icon" aria-hidden="true">
        <ArrowLeft size={17} strokeWidth={2} />
      </span>
      {children}
    </Link>
  );
}
