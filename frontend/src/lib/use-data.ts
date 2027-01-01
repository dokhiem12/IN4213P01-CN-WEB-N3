"use client";
import { useEffect, useState } from "react";
import { api, type Session } from "@/lib/api";

/** Loads an API resource for the signed-in account, or a public one without a session; pass a null path to skip loading. */
export function useData<T>(path: string | null, session: Session | null) {
  const key = (session?.account.id ?? "guest") + "/" + path;
  const [response, setResponse] = useState<{ key: string; data: T | null; error: string } | null>(null);
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    if (!path) return;
    let active = true;
    api<T>(path, session)
      .then((value) => {
        if (active) {
          setResponse({ key, data: value, error: "" });
        }
      })
      .catch((error) => {
        if (active) setResponse({ key, data: null, error: error.message });
      });
    return () => {
      active = false;
    };
  }, [path, key, session, revision]);
  return {
    data: response?.key === key ? response.data : null,
    error: response?.key === key ? response.error : "",
    reload: () => setRevision((x) => x + 1),
  };
}
