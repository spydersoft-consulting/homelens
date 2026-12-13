import { useEffect, useState } from "react";

const MIN_REFRESH_SECONDS = 5;

/** A plugin's data, refreshed on its interval. A failed refresh keeps the last data and marks it stale. */
export function usePluginData(id: string, refreshSeconds: number | null) {
  const [state, setState] = useState<{ data: unknown; stale: boolean }>({ data: undefined, stale: false });

  useEffect(() => {
    let cancelled = false;
    const load = async () => {
      try {
        const response = await fetch(`/api/plugins/${id}/data`, { signal: AbortSignal.timeout(10_000) });
        if (!response.ok) throw new Error(response.statusText);
        const data: unknown = await response.json();
        if (!cancelled) setState({ data, stale: false });
      } catch {
        if (!cancelled) setState((previous) => ({ ...previous, stale: true }));
      }
    };

    void load();
    const timer = setInterval(load, Math.max(refreshSeconds ?? 60, MIN_REFRESH_SECONDS) * 1000);
    return () => {
      cancelled = true;
      clearInterval(timer);
    };
  }, [id, refreshSeconds]);

  return state;
}
