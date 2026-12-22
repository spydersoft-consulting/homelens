import { useState } from "react";
import { send } from "../api";
import { Field, type SettingField } from "./SettingsForm";

export interface ConnectionType {
  id: string;
  name: string;
  fields: SettingField[];
  testable: boolean;
  /** For a type that signs in to an account. */
  redirectUri?: string | null;
  scopes?: string[] | null;
}

export interface Connection {
  id: string;
  type: string;
  name: string;
  values: Record<string, unknown>;
  usedBy: string[];
  connected?: boolean;
}

export interface Connections {
  types: ConnectionType[];
  connections: Connection[];
}

interface Props {
  type: ConnectionType;
  connection?: Connection;
  onSaved: (id: string) => void;
  onRemoved?: () => void;
}

const readText = (file: File) =>
  new Promise<string>((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result));
    reader.onerror = () => reject(new Error("The file could not be read."));
    reader.readAsText(file);
  });

/** One connection, new or saved. It is not a form element, as it also sits inside a plugin's settings form. */
export function ConnectionForm({ type, connection, onSaved, onRemoved }: Props) {
  const [name, setName] = useState(connection?.name ?? type.name);
  const [changes, setChanges] = useState<Record<string, unknown>>({});
  const [message, setMessage] = useState<string>();
  const changed = !connection || name !== connection.name || Object.keys(changes).length > 0;

  const attempt = async (action: () => Promise<void>) => {
    try {
      await action();
    } catch (error) {
      setMessage((error as Error).message);
    }
  };

  const loadClient = (file: File) =>
    attempt(async () => {
      const json = JSON.parse(await readText(file)) as Record<string, Record<string, unknown> | undefined>;
      const client = json.web ?? json.installed;
      if (typeof client?.client_id !== "string" || typeof client.client_secret !== "string") {
        throw new Error("That is not a client file from Google.");
      }
      setChanges((previous) => ({ ...previous, clientId: client.client_id, clientSecret: client.client_secret }));
      setMessage("Loaded. Save the connection to keep it.");
    });

  const save = () =>
    attempt(async () => {
      if (connection) {
        await send("PUT", `/connections/${connection.id}`, { name, values: changes });
        setMessage("Saved.");
        setChanges({});
        onSaved(connection.id);
      } else {
        const response = await send("POST", "/connections", { type: type.id, name, values: changes });
        onSaved(((await response.json()) as { id: string }).id);
      }
    });

  const test = () =>
    attempt(async () => {
      setMessage("Testing…");
      const response = await send("POST", `/connections/${connection!.id}/test`);
      setMessage(((await response.json()) as { message: string }).message);
    });

  const connect = () =>
    attempt(async () => {
      const response = await send("POST", `/connections/${connection!.id}/oauth`);
      window.location.assign(((await response.json()) as { url: string }).url);
    });

  const disconnect = () =>
    attempt(async () => {
      await send("DELETE", `/connections/${connection!.id}/oauth`);
      setMessage("Disconnected.");
      onSaved(connection!.id);
    });

  const remove = () =>
    attempt(async () => {
      await send("DELETE", `/connections/${connection!.id}`);
      onRemoved?.();
    });

  return (
    <div
      className="space-y-3"
      onKeyDown={(event) => {
        if (event.key !== "Enter" || !(event.target instanceof HTMLInputElement)) return;
        event.preventDefault();
        if (changed) void save();
      }}
    >
      <div className="grid gap-3 sm:grid-cols-2">
        <label className="block">
          Connection name
          <input className="field" autoComplete="off" value={name} onChange={(e) => setName(e.target.value)} />
        </label>
        {type.fields.map((field) => (
          <Field
            key={field.name}
            field={field}
            value={field.name in changes ? changes[field.name] : connection?.values[field.name]}
            onChange={(value) => setChanges((previous) => ({ ...previous, [field.name]: value }))}
          />
        ))}
      </div>
      {type.id === "google" && (
        <label className="block">
          Client file from Google (JSON)
          <input
            className="field"
            type="file"
            accept="application/json,.json"
            onChange={(e) => {
              const file = e.target.files?.[0];
              if (file) void loadClient(file);
              e.target.value = "";
            }}
          />
        </label>
      )}
      {type.redirectUri && (
        <p className="text-sm text-muted">
          Register this redirect address with the provider: <code className="break-all">{type.redirectUri}</code>
        </p>
      )}
      {connection?.connected && <p>Account connected.</p>}
      {!!connection?.usedBy.length && <p className="text-sm text-muted">Used by {connection.usedBy.join(", ")}.</p>}
      <div className="flex flex-wrap items-center gap-3">
        <button type="button" className="button button-primary" disabled={!changed} onClick={() => void save()}>
          Save connection
        </button>
        {connection && type.redirectUri && (
          <button type="button" className="button" disabled={changed} onClick={() => void connect()}>
            {connection.connected ? "Connect again" : "Connect account"}
          </button>
        )}
        {connection?.connected && (
          <button type="button" className="button" onClick={() => void disconnect()}>
            Disconnect
          </button>
        )}
        {connection && type.testable && (
          <button type="button" className="button" disabled={changed} onClick={() => void test()}>
            Test
          </button>
        )}
        {connection && onRemoved && (
          <button type="button" className="button button-danger ml-auto" onClick={() => void remove()}>
            Remove
          </button>
        )}
        {message && (
          <p role="status" className="text-warn">
            {message}
          </p>
        )}
      </div>
    </div>
  );
}
