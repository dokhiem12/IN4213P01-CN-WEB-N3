"use client";
import { useEffect, useState } from "react";
import { api, type Session } from "@/lib/api";

/** Loads an API resource for the signed-in account, or a public one without a session; pass a null path to skip loading. */
export function useData<T>(path: string | null, session: Session | null) {
  const key = (session?.account.id ?? "guest") + "/" + path;
  const [response, setResponse] = useState<{ key: string; data: T | null; error: string; revision: number } | null>(null);
  const [revision, setRevision] = useState(0);

  useEffect(() => {
    if (!path) return;
    const controller = new AbortController();
    api<T>(path, session, "GET", undefined, controller.signal)
      .then((value) => {
        if (!controller.signal.aborted) {
          setResponse({ key, data: value, error: "", revision });
        }
      })
      .catch((error) => {
        if (!controller.signal.aborted) {
          setResponse({ key, data: null, error: (error as Error).message, revision });
        }
      });
    return () => {
      controller.abort();
    };
  }, [path, key, session, revision]);

  const current = response?.key === key ? response : null;
  const reloading = Boolean(path) && (current === null || current.revision !== revision);

  return {
    data: current ? current.data : null,
    error: current ? current.error : "",
    reloading,
    reload: () => setRevision((x) => x + 1),
  };
}
