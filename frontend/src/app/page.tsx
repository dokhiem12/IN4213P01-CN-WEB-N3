"use client";

import { usePathname } from "next/navigation";
import { Home } from "@/features/home";
import { useSession } from "@/features/auth-context";

export default function Page() {
  const path = usePathname();
  const { session } = useSession();
  return <Home loginOpen={path === "/login" && !session} />;
}
