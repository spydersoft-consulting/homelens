import { useEffect, useState } from "react";
import type { PluginInfo } from "./types";

const RETRY_MS = 10_000;

/** The installed plugins, retrying until the server answers. */
export function usePlugins() {
  const [plugins, setPlugins] = useState<PluginInfo[]>();
  const [unreachable, setUnreachable] = useState(false);

  useEffect(() => {
    let cancelled = false;
    let timer: ReturnType<typeof setTimeout>;

    const load = async () => {
      try {
        const response = await fetch("/api/plugins", { signal: AbortSignal.timeout(RETRY_MS) });
        if (!response.ok) throw new Error(response.statusText);
        const body = (await response.json()) as PluginInfo[];
        if (cancelled) return;
        setPlugins(body);
        setUnreachable(false);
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
  }, []);

  return { plugins, unreachable };
}
