import { send } from "../api";
import { useResource } from "../useResource";

interface Status {
  supported: boolean;
  ready?: boolean;
  connected?: boolean;
  redirectUri?: string;
}

/** For a plugin that acts for an account: sends the administrator to give or withdraw consent. */
export function AccountConnection({ plugin }: { plugin: string }) {
  const path = `/plugins/${plugin}/oauth`;
  const { data: status, reload } = useResource<Status>(path);
  if (!status?.supported) return null;

  const connect = async () => {
    const response = await send("POST", path);
    window.location.assign(((await response.json()) as { url: string }).url);
  };

  const disconnect = async () => {
    await send("DELETE", path);
    reload();
  };

  return (
    <div className="mt-4 space-y-2">
      <p className="text-slate-400">
        Register this redirect address with the account provider: <code>{status.redirectUri}</code>
      </p>
      {status.connected && <p>Account connected.</p>}
      <div className="flex gap-3">
        <button className="button" disabled={!status.ready} onClick={() => void connect()}>
          {status.connected ? "Connect again" : "Connect account"}
        </button>
        {status.connected && (
          <button className="button" onClick={() => void disconnect()}>
            Disconnect
          </button>
        )}
      </div>
    </div>
  );
}
