"use client";

import Link from "next/link";
import type { MouseEvent } from "react";

export function CampusBrand() {
  function handleClick(event: MouseEvent<HTMLAnchorElement>) {
    if (typeof window !== "undefined" && window.location.pathname === "/") {
      event.preventDefault();
      if (window.location.hash) {
        window.history.replaceState(null, "", "/");
        window.dispatchEvent(new HashChangeEvent("hashchange"));
      }
      const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
      window.scrollTo({ top: 0, behavior: reduceMotion ? "auto" : "smooth" });
    }
  }

  return (
    <Link href="/" className="campus-brand" aria-label="Lao động sinh viên – Trang chủ" onClick={handleClick}>
      <svg viewBox="0 0 44 44" width="40" height="40" aria-hidden="true">
        <rect width="44" height="44" rx="13" fill="currentColor" />
        <path d="M7 21q8 0 14 6v10q-5-5-14-6zm30 0q-8 0-14 6v10q5-5 14-6z" fill="#fff"/>
        <path d="M22 24q0-14 12-16 0 12-12 16m-2-1Q10 22 10 12q11 1 10 11" fill="#bced75"/>
      </svg>
      <span>Lao động sinh viên</span>
    </Link>
  );
}
