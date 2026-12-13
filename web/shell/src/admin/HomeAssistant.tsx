import { useState, type FormEvent } from "react";
import { send } from "../api";
import { useResource } from "../useResource";

interface Connection {
  url: string | null;
  tokenSet: boolean;
}

interface Entities {
  entities: unknown[];
  error: string | null;
}

/** The one Home Assistant connection the plugins share. */
export function HomeAssistant() {
  const { data: saved, reload } = useResource<Connection>("/home-assistant");
  const { data: found, reload: retry } = useResource<Entities>("/home-assistant/entities");
  const [url, setUrl] = useState<string>();
  const [token, setToken] = useState("");
  const [message, setMessage] = useState<string>();

  if (!saved) return null;
  const address = url ?? saved.url ?? "";

  const save = async (event: FormEvent) => {
    event.preventDefault();
    try {
      await send("PUT", "/home-assistant", { url: address, token: token || null });
      setMessage("Saved.");
      setToken("");
      reload();
      retry();
    } catch (error) {
      setMessage((error as Error).message);
    }
  };

  return (
    <section className="mt-8">
      <h2 className="text-2xl font-light">Home Assistant</h2>
      <p className="text-slate-400">Optional. Leave the address empty to disconnect.</p>
      <form className="mt-3 max-w-3xl space-y-3" onSubmit={(e) => void save(e)}>
        <label className="block">
          Address
          <input
            className="field"
            placeholder="http://homeassistant.local:8123"
            value={address}
            onChange={(e) => setUrl(e.target.value)}
          />
        </label>
        <label className="block">
          Long-lived access token
          <input
            className="field"
            type="password"
            autoComplete="off"
            placeholder={saved.tokenSet ? "Saved. Type to replace it." : ""}
            value={token}
            onChange={(e) => setToken(e.target.value)}
          />
        </label>
        <button className="button">Save connection</button>
        {message && <p className="text-amber-400">{message}</p>}
        {found?.error && <p className="text-amber-400">{found.error}</p>}
        {!!found?.entities.length && <p>Connected: {found.entities.length} entities.</p>}
      </form>
    </section>
  );
}
