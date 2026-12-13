import { useMemo } from "react";
import { API, send } from "../api";

/** The calls a widget may make to its own plugin. */
export function usePluginBridge(plugin: string) {
  return useMemo(() => {
    const base = `/plugins/${plugin}`;
    return {
      act: async (action: string, args: object = {}) => {
        await send("POST", `${base}/actions/${encodeURIComponent(action)}`, args);
      },
      detail: async <T>(key: string) =>
        (await (await send("GET", `${base}/details/${encodeURIComponent(key)}`)).json()) as T,
      fileUrl: (key: string) => `${API}${base}/files/${encodeURIComponent(key)}`,
    };
  }, [plugin]);
}
