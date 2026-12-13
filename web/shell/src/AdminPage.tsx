import { usePlugins } from "./plugins/usePlugins";
import { usePluginStates } from "./plugins/usePluginStates";

export function AdminPage() {
  const { plugins, unreachable } = usePlugins();
  const states = usePluginStates();

  return (
    <main className="p-6 md:p-10">
      <h1 className="text-4xl font-light">Administration</h1>
      {unreachable && <p className="mt-4 text-amber-400">server unreachable</p>}
      <ul className="mt-6 space-y-3">
        {plugins?.map((plugin) => (
          <li key={plugin.id} className="rounded-2xl bg-slate-900 p-4">
            <p>
              <strong>{plugin.name}</strong> {plugin.version} <span className="text-slate-400">{plugin.status}</span>
            </p>
            {plugin.error && <p className="text-amber-400">{plugin.error}</p>}
            {states[plugin.id]?.error && <p className="text-amber-400">{states[plugin.id].error}</p>}
          </li>
        ))}
      </ul>
    </main>
  );
}
