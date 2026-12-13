import { useCallback, useEffect, useState } from "react";
import { API } from "./api";

const RETRY_MS = 10_000;

/** A GET, retried until the server answers, and repeated every `refreshMs` when given. No content reads as null. */
export function useResource<T>(path: string, refreshMs?: number) {
  const [data, setData] = useState<T>();
  const [unreachable, setUnreachable] = useState(false);
  const [version, setVersion] = useState(0);
  const reload = useCallback(() => setVersion((previous) => previous + 1), []);

  useEffect(() => {
    let cancelled = false;
    let timer: ReturnType<typeof setTimeout>;

    const load = async () => {
      try {
        const response = await fetch(API + path, { signal: AbortSignal.timeout(RETRY_MS) });
        if (!response.ok) throw new Error(response.statusText);
        const body = (response.status === 204 ? null : await response.json()) as T;
        if (cancelled) return;
        setData(body);
        setUnreachable(false);
        if (refreshMs) timer = setTimeout(load, refreshMs);
      } catch {
        if (cancelled) return;
        setUnreachable(true);
        timer = setTimeout(load, RETRY_MS);
      }
    };

    void load();
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [path, refreshMs, version]);

  return { data, unreachable, reload };
}
