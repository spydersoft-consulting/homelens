import { useState } from "react";
import { useSearchParams } from "react-router-dom";
import { useResource } from "../useResource";
import { ConnectionForm, type Connections as All } from "./ConnectionForm";

/** The services and credentials that plugins share. */
export function Connections() {
  const { data, reload } = useResource<All>("/connections");
  const [open, setOpen] = useState<string>();
  const [adding, setAdding] = useState<string>();
  const [search] = useSearchParams();

  if (!data) return null;
  const typeOf = (id: string) => data.types.find((type) => type.id === id);
  const added = adding ? typeOf(adding) : undefined;
  const hasHome = data.connections.some((connection) => connection.type === "home-assistant");

  return (
    <section>
      <h2 className="page-title">Connections</h2>
      <p className="text-muted">Services and sign-ins, kept here once for every plugin that uses them.</p>
      {search.get("connect") === "failed" && <p className="text-warn">The account was not connected. Try again.</p>}
      <div className="mt-4 space-y-2">
        {data.connections.map((connection) => {
          const type = typeOf(connection.type);
          const shown = open === connection.id;
          return (
            <div key={connection.id} className="card p-0">
              <button
                className="disclosure"
                aria-expanded={shown}
                onClick={() => setOpen(shown ? undefined : connection.id)}
              >
                <span>
                  <span className="font-medium">{connection.name}</span>{" "}
                  <span className="ml-2 rounded-md bg-raised px-2 py-0.5 text-xs text-muted">
                    {type?.name ?? connection.type}
                  </span>
                </span>
                <span aria-hidden className="text-muted">
                  {shown ? "▾" : "▸"}
                </span>
              </button>
              {shown && type && (
                <div className="border-t border-raised p-4">
                  <ConnectionForm type={type} connection={connection} onSaved={reload} onRemoved={reload} />
                </div>
              )}
            </div>
          );
        })}
        <label className="label block max-w-xs pt-4">
          Add a connection
          <select className="field" value={adding ?? ""} onChange={(e) => setAdding(e.target.value || undefined)}>
            <option value="">Choose a kind</option>
            {data.types
              .filter((type) => !(hasHome && type.id === "home-assistant"))
              .map((type) => (
                <option key={type.id} value={type.id}>
                  {type.name}
                </option>
              ))}
          </select>
        </label>
        {added && (
          <div className="card">
            <ConnectionForm
              key={added.id}
              type={added}
              onSaved={(id) => {
                setAdding(undefined);
                setOpen(id);
                reload();
              }}
            />
          </div>
        )}
      </div>
    </section>
  );
}
