import { useState } from "react";
import { usePlugins } from "../plugins/usePlugins";
import { usePluginStates } from "../plugins/usePluginStates";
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
          <li key={plugin.id} className="rounded-2xl bg-slate-900 p-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <p>
                <strong>{plugin.name}</strong> {plugin.version} <span className="text-slate-400">{plugin.status}</span>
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
            {plugin.error && <p className="text-amber-400">{plugin.error}</p>}
            {states[plugin.id]?.error && <p className="text-amber-400">{states[plugin.id].error}</p>}
            {open === plugin.id && <SettingsForm plugin={plugin.id} />}
          </li>
        ))}
      </ul>
    </section>
  );
}
