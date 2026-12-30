/** Either a module of the plugin's remote, or a kind the shell draws itself. */
export interface WidgetInfo {
  id: string;
  expose?: string | null;
  kind?: "list" | "stat" | null;
  name?: string | null;
  description?: string | null;
}

/** One entry of GET /api/v1/plugins. */
export interface PluginInfo {
  id: string;
  name: string;
  version: string | null;
  status: "loaded" | "failed" | "disabled";
  error: string | null;
  entry: string | null;
  /** Where the remote is served from, when not from this server. */
  remoteOrigin?: string | null;
  widgets: WidgetInfo[];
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

/** The plugin's name, followed by the widget's when the plugin has more than one. */
export function widgetLabel(plugin: PluginInfo, widgetId: string): string {
  if (plugin.widgets.length < 2) return plugin.name;
  const widget = plugin.widgets.find((candidate) => candidate.id === widgetId);
  return `${plugin.name}: ${widget?.name || widgetId}`;
}
