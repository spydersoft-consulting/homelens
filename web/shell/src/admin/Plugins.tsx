import { useState } from "react";
import { usePlugins } from "../plugins/usePlugins";
import { usePluginStates } from "../plugins/usePluginStates";
import { Packages } from "./Packages";
import { SettingsForm } from "./SettingsForm";

export function Plugins() {
  const { plugins } = usePlugins();
  const states = usePluginStates();
  const [chosen, setChosen] = useState<string>();
  const loaded = plugins?.filter((plugin) => plugin.status === "loaded");
  const open = loaded?.find((plugin) => plugin.id === chosen) ?? loaded?.[0];

  return (
    <section>
      <h2 className="text-2xl font-light">Plugins</h2>
      <div className="mt-3 lg:flex lg:items-start lg:gap-8">
        <div className="shrink-0 lg:w-72">
          <ul className="space-y-1">
            {plugins?.map((plugin) => {
              const error = plugin.error ?? states[plugin.id]?.error;
              return (
                <li key={plugin.id}>
                  {plugin.status === "loaded" ? (
                    <button
                      className={`w-full cursor-pointer rounded-xl px-3 py-2 text-left hover:bg-surface ${plugin === open ? "bg-raised" : ""}`}
                      aria-label={`${plugin.name} settings`}
                      aria-pressed={plugin === open}
                      onClick={() => setChosen(plugin.id)}
                    >
                      {plugin.name}
                    </button>
                  ) : (
                    <p className="px-3 py-2">
                      {plugin.name} <span className="text-muted">{plugin.status}</span>
                    </p>
                  )}
                  {error && <p className="px-3 text-sm text-warn">{error}</p>}
                </li>
              );
            })}
          </ul>
          <Packages />
        </div>
        {open && (
          <div className="mt-6 min-w-0 flex-1 rounded-2xl bg-surface/50 p-4 lg:mt-0">
            <h3 className="text-xl">{open.name}</h3>
            <p className="text-muted">
              Version {open.version}
              {open.remoteOrigin && ` · widgets from ${open.remoteOrigin}`}
            </p>
            <SettingsForm key={open.id} plugin={open.id} />
          </div>
        )}
      </div>
    </section>
  );
}
