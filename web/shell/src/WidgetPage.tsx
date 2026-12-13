import type { AnimationLevel } from "@spydersoft/homelens-sdk";
import { PluginWidget } from "./plugins/PluginWidget";
import { usePlugins } from "./plugins/usePlugins";
import { usePluginStates } from "./plugins/usePluginStates";

/** The widgets of every loaded plugin, for the kiosk and display pages. */
export function WidgetPage({ title, animation }: { title: string; animation: AnimationLevel }) {
  const { plugins, unreachable } = usePlugins();
  const states = usePluginStates();

  return (
    <main className="min-h-screen p-10">
      <h1 className="sr-only">{title}</h1>
      {unreachable && <p className="text-amber-400">server unreachable</p>}
      <div className="grid gap-8 md:grid-cols-2 xl:grid-cols-3">
        {plugins
          ?.filter((plugin) => plugin.status === "loaded")
          .flatMap((plugin) =>
            plugin.widgets.map((widget) => (
              <PluginWidget
                key={`${plugin.id}/${widget.id}`}
                plugin={plugin}
                expose={widget.expose}
                state={states[plugin.id]}
                animation={animation}
              />
            )),
          )}
      </div>
    </main>
  );
}
