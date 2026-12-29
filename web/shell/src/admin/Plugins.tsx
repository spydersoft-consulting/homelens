import { useState } from "react";
import { usePlugins } from "../plugins/usePlugins";
import { usePluginStates } from "../plugins/usePluginStates";
import { useResource } from "../useResource";
import { Feeds } from "./Feeds";
import { Packages, type PackageList } from "./Packages";
import { SettingsForm } from "./SettingsForm";

export function Plugins() {
  const { plugins } = usePlugins();
  const states = usePluginStates();
  const { data: packages, reload } = useResource<PackageList>("/plugins/packages");
  const [chosen, setChosen] = useState<string>();
  const loaded = plugins?.filter((plugin) => plugin.status === "loaded");
  const open = loaded?.find((plugin) => plugin.id === chosen) ?? loaded?.[0];

  return (
    <section>
      <h2 className="page-title">Plugins</h2>
      <div className="mt-4 lg:flex lg:items-start lg:gap-6">
        <div className="shrink-0 lg:w-72">
          <ul className="card space-y-1 p-2">
            {plugins?.map((plugin) => {
              const error = plugin.error ?? states[plugin.id]?.error;
              return (
                <li key={plugin.id}>
                  {plugin.status === "loaded" ? (
                    <button
                      className={`w-full cursor-pointer rounded-lg px-3 py-2 text-left hover:bg-surface ${plugin === open ? "bg-raised font-medium" : ""}`}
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
                  {error && <p className="px-3 pb-1 text-sm text-warn">{error}</p>}
                </li>
              );
            })}
          </ul>
          <Packages data={packages} reload={reload} />
        </div>
        {open && (
          <div className="card mt-6 max-w-4xl min-w-0 flex-1 lg:mt-0">
            <h3 className="card-title">{open.name}</h3>
            <p className="text-sm text-muted">
              Version {open.version}
              {open.remoteOrigin && ` · widgets from ${open.remoteOrigin}`}
            </p>
            <SettingsForm key={open.id} plugin={open.id} />
          </div>
        )}
      </div>
      {packages?.uploadAllowed && <Feeds packages={packages.packages} onInstalled={reload} />}
    </section>
  );
}
