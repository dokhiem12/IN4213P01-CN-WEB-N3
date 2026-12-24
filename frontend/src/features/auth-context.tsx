"use client";
import { createContext, useContext, useEffect, useState, type Dispatch, type SetStateAction } from "react";
import { apiRequest, type Account, type Session } from "@/lib/api";

const AuthContext = createContext<{
  session: Session | null;
  setSession: Dispatch<SetStateAction<Session | null>>;
  loading: boolean;
} | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [session, setSession] = useState<Session | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    const controller = new AbortController();
    apiRequest("auth/me", null, "GET", undefined, controller.signal)
      .then((res) => res.json() as Promise<Account>)
      .then((account) => {
        if (controller.signal.aborted) return;
        setSession((current) => current ?? { accessToken: "", expiresAt: "", account });
      })
      .catch(() => {
        // Unauthenticated or aborted: leave session as-is.
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, []);

  return <AuthContext.Provider value={{ session, setSession, loading }}>{children}</AuthContext.Provider>;
}

export function useSession() {
  const context = useContext(AuthContext);
  if (!context) throw new Error("AuthProvider is required.");
  return context;
}
