import { loadRemote, registerRemotes } from "@module-federation/runtime";
import type { WidgetProps } from "@spydersoft/homelens-sdk";
import type { ComponentType } from "react";

const LOAD_TIMEOUT_MS = 8000;

export type Widget = ComponentType<WidgetProps>;

const registered = new Set<string>();

export async function loadWidget(plugin: string, entry: string, expose: string): Promise<Widget> {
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
