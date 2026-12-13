import { usePlugins } from "../plugins/usePlugins";
import { usePluginStates } from "../plugins/usePluginStates";

export function Plugins() {
  const { plugins } = usePlugins();
  const states = usePluginStates();

  return (
    <section className="mt-8">
      <h2 className="text-2xl font-light">Plugins</h2>
      <ul className="mt-3 space-y-3">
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
    </section>
  );
}
