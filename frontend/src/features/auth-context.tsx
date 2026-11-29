"use client";
import { createContext, useContext, useState, type Dispatch, type SetStateAction } from "react";
import type { Session } from "@/lib/api";
const AuthContext = createContext<{
  session: Session | null;
  setSession: Dispatch<SetStateAction<Session | null>>;
} | null>(null);
export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [session, setSession] = useState<Session | null>(null);
  return <AuthContext.Provider value={{ session, setSession }}>{children}</AuthContext.Provider>;
}
export function useSession() {
  const context = useContext(AuthContext);
  if (!context) throw new Error("AuthProvider is required.");
  return context;
}
