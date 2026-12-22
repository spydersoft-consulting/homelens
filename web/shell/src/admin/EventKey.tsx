import { useState } from "react";
import { send } from "../api";
import { useResource } from "../useResource";

/** The key that lets automations put notices on the screens. */
export function EventKey() {
  const { data, reload } = useResource<{ set: boolean }>("/event-key");
  const [key, setKey] = useState<string>();
  if (!data) return null;

  const create = async () => {
    if (data.set && !confirm("Replace the key? Automations using the old one stop working.")) return;
    const response = await send("POST", "/event-key");
    setKey(((await response.json()) as { key: string }).key);
    reload();
  };

  const remove = async () => {
    await send("DELETE", "/event-key");
    setKey(undefined);
    reload();
  };

  return (
    <section className="max-w-3xl">
      <h2 className="page-title">Events</h2>
      <div className="card mt-4 space-y-3">
        <p className="text-muted">
          Run the screens from a phone at{" "}
          <a className="underline" href="/control">
            /control
          </a>
          . An automation can post a notice to <code>{`${window.location.origin}/api/v1/notices`}</code> with the header{" "}
          <code>X-HomeLens-Key</code>.
        </p>
        <div className="flex gap-3">
          <button className="button" onClick={() => void create()}>
            {data.set ? "Replace the event key" : "Create an event key"}
          </button>
          {data.set && (
            <button className="button button-danger" onClick={() => void remove()}>
              Delete the event key
            </button>
          )}
        </div>
        {key && (
          <p>
            Copy it now; it is not shown again: <code className="break-all">{key}</code>
          </p>
        )}
      </div>
    </section>
  );
}
