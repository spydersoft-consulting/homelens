import { useState } from "react";
import { usePlugins } from "../plugins/usePlugins";
import { usePluginStates } from "../plugins/usePluginStates";
import { Packages } from "./Packages";
import { SettingsForm } from "./SettingsForm";

export function Plugins() {
  const { plugins } = usePlugins();
  const states = usePluginStates();
  const [open, setOpen] = useState<string>();

  return (
    <section className="mt-8">
      <h2 className="text-2xl font-light">Plugins</h2>
      <ul className="mt-3 space-y-3">
        {plugins?.map((plugin) => (
          <li key={plugin.id} className="rounded-2xl bg-surface p-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <p>
                <strong>{plugin.name}</strong> {plugin.version} <span className="text-muted">{plugin.status}</span>
                {plugin.remoteOrigin && <span className="text-muted"> · widgets from {plugin.remoteOrigin}</span>}
              </p>
              {plugin.status === "loaded" && (
                <button
                  className="button"
                  aria-expanded={open === plugin.id}
                  onClick={() => setOpen(open === plugin.id ? undefined : plugin.id)}
                >
                  {plugin.name} settings
                </button>
              )}
            </div>
            {plugin.error && <p className="text-warn">{plugin.error}</p>}
            {states[plugin.id]?.error && <p className="text-warn">{states[plugin.id].error}</p>}
            {open === plugin.id && <SettingsForm plugin={plugin.id} />}
          </li>
        ))}
      </ul>
      <Packages />
    </section>
  );
}
