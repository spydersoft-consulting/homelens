import { loadRemote, registerRemotes } from "@module-federation/runtime";
import type { WidgetProps } from "@spydersoft/homelens-sdk";
import type { ComponentType } from "react";
import { ListWidget, StatWidget } from "./SimpleWidgets";
import type { PluginInfo, WidgetInfo } from "./types";

const builtInWidgets = { list: ListWidget, stat: StatWidget };
const LOAD_TIMEOUT_MS = 8000;

export type Widget = ComponentType<WidgetProps>;

const registered = new Set<string>();

export async function loadWidget({ id: plugin, entry }: PluginInfo, { expose, kind }: WidgetInfo): Promise<Widget> {
  if (kind) return builtInWidgets[kind];
  if (!entry || !expose) throw new Error("the plugin has no remote");
  if (!registered.has(plugin)) {
    registerRemotes([{ name: plugin, entry, type: "module" }]);
    registered.add(plugin);
  }

  let timer: ReturnType<typeof setTimeout> | undefined;
  const timeout = new Promise<never>((_, reject) => {
    timer = setTimeout(() => reject(new Error(`timed out after ${LOAD_TIMEOUT_MS} ms`)), LOAD_TIMEOUT_MS);
  });

  try {
    const module = await Promise.race([loadRemote<{ default: Widget }>(`${plugin}/${expose}`), timeout]);
    if (!module) throw new Error("remote returned no module");
    return module.default;
  } finally {
    clearTimeout(timer);
  }
}
