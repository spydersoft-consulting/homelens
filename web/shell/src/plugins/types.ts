/** One entry of GET /api/v1/plugins. */
export interface PluginInfo {
  id: string;
  name: string;
  version: string | null;
  status: "loaded" | "failed" | "disabled";
  error: string | null;
  entry: string | null;
  widgets: { id: string; expose: string }[];
  refreshSeconds: number | null;
}

/** A "plugin" event from GET /api/v1/events. */
export interface PluginState {
  id: string;
  data: unknown;
  stale: boolean;
  error: string | null;
  updatedAt: string | null;
}
