/** One entry of GET /api/plugins. */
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
