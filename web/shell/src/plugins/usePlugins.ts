import { useEffect, useRef } from "react";
import { useResource } from "../useResource";
import type { PluginInfo } from "./types";

/** The installed plugins, retrying until the server answers. */
export function usePlugins(refreshMs?: number) {
  const { data: plugins, unreachable } = useResource<PluginInfo[]>("/plugins", refreshMs);
  return { plugins, unreachable };
}

/** Reloads the page when plugins are added, removed or updated: a remote already loaded cannot be replaced. */
export function useReloadOnChange(plugins: PluginInfo[] | undefined) {
  const first = useRef<string>(undefined);

  useEffect(() => {
    if (!plugins) return;
    const installed = JSON.stringify(plugins.map((p) => [p.id, p.version, p.widgets.map((w) => w.id)]));
    first.current ??= installed;
    if (first.current !== installed) window.location.reload();
  }, [plugins]);
}
