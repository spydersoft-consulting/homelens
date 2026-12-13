import { useResource } from "../useResource";
import type { PluginInfo } from "./types";

/** The installed plugins, retrying until the server answers. */
export function usePlugins() {
  const { data: plugins, unreachable } = useResource<PluginInfo[]>("/plugins");
  return { plugins, unreachable };
}
