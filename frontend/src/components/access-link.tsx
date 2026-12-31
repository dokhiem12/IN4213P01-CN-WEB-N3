"use client";

import Link from "next/link";
import type { ReactNode } from "react";

type AccessLinkProps = {
  href: string;
  className: string;
  children: ReactNode;
  onOpen?: () => void;
};

// Keep the live homepage (scroll position, expanded answers) behind the dialog.
// Direct links and new tabs still resolve through the normal /login route.
export function AccessLink({ href, className, children, onOpen }: AccessLinkProps) {
  const login = href === "/login" || href.startsWith("/login?");
  return (
    <Link href={href} className={className} aria-haspopup={login ? "dialog" : undefined}
      onNavigate={event => {
        onOpen?.();
        if (!login) return;
        event.preventDefault();
        window.history.pushState({ campusLogin: true }, "", href);
      }}>
      {children}
    </Link>
  );
}
