import { useState } from "react";
import { send } from "../api";
import { useResource } from "../useResource";
import type { Connections } from "./ConnectionForm";
import { newer } from "./newer";
import { Field } from "./SettingsForm";

export interface InstalledPackage {
  id: string;
  version: string | null;
  state: "installed" | "pending-install" | "pending-removal";
  packageId?: string | null;
  feed?: string | null;
}

interface Found {
  plugins: { packageId: string; version: string; title: string | null; description: string | null; by: string }[];
  error: string | null;
}

interface Versions {
  versions: string[];
  error: string | null;
}

const feedField = {
  name: "feed",
  kind: "connection" as const,
  label: "Feed",
  help: null,
  secret: false,
  choices: ["nuget-feed"],
  items: null,
};

interface RowProps {
  feed: string;
  packageId: string;
  title: string;
  description?: string | null;
  installed?: InstalledPackage;
  onInstalled: () => void;
}

function Row({ feed, packageId, title, description, installed, onInstalled }: RowProps) {
  const { data } = useResource<Versions>(
    `/plugins/packages/versions?feed=${encodeURIComponent(feed)}&package=${encodeURIComponent(packageId)}`,
  );
  const [picked, setPicked] = useState<string>();
  const [message, setMessage] = useState<string>();
  const versions = data?.versions ?? [];
  const update = installed?.version ? newer(versions, installed.version) : undefined;
  const latest = [...versions].reverse().find((version) => !version.includes("-")) ?? versions[versions.length - 1];
  const version = picked ?? update ?? installed?.version?.split("+")[0] ?? latest ?? "";

  const same = version === installed?.version?.split("+")[0];

  const install = async () => {
    setMessage(undefined);
    try {
      await send("POST", "/plugins/packages/install", { feed, package: packageId, version });
      onInstalled();
    } catch (error) {
      setMessage((error as Error).message);
    }
  };

  return (
    <li className="rounded-xl p-3 ring-1 ring-raised">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0 flex-1">
          <strong>{title}</strong>
          {update && <span className="ml-2 text-sm text-warn">{update} available</span>}
          {description && <p className="text-sm text-muted">{description}</p>}
        </div>
        <select
          className="field mt-0 w-auto"
          aria-label={`Version of ${packageId}`}
          value={version}
          onChange={(e) => setPicked(e.target.value)}
        >
          {[...versions].reverse().map((candidate) => (
            <option key={candidate}>{candidate}</option>
          ))}
        </select>
        <button
          type="button"
          className="button"
          aria-label={`Install ${packageId}`}
          disabled={!version || same}
          onClick={() => void install()}
        >
          {same ? "Installed" : "Install"}
        </button>
      </div>
      {(message ?? data?.error) && <p className="text-sm text-warn">{message ?? data?.error}</p>}
    </li>
  );
}

function Available({ feed, packages, onInstalled }: Omit<Props, "allowed"> & { feed: string }) {
  const { data } = useResource<Found>(`/plugins/packages/available?feed=${encodeURIComponent(feed)}`);

  if (!data) return <p className="text-sm text-muted">Asking the feed…</p>;
  if (data.error) return <p className="text-sm text-warn">{data.error}</p>;
  if (!data.plugins.length) return <p className="text-sm text-muted">The feed has no HomeLens plugins.</p>;

  return (
    <ul className="space-y-2">
      {data.plugins.map((plugin) => (
        <Row
          key={plugin.packageId}
          feed={feed}
          packageId={plugin.packageId}
          title={plugin.title || plugin.packageId}
          description={[plugin.by && `by ${plugin.by}`, plugin.description].filter(Boolean).join(" · ")}
          installed={packages.find((p) => p.packageId?.toLowerCase() === plugin.packageId.toLowerCase())}
          onInstalled={onInstalled}
        />
      ))}
    </ul>
  );
}

interface Props {
  packages: InstalledPackage[];
  onInstalled: () => void;
}

/** Plugins installed from a feed, with what is newer, and the rest of what a chosen feed offers. */
export function Feeds({ packages, onInstalled }: Props) {
  const { data: connections } = useResource<Connections>("/connections");
  const [chosen, setChosen] = useState<string | null>();
  const first = connections?.connections.find((connection) => connection.type === "nuget-feed")?.id;
  const feed = chosen === undefined ? first : chosen;
  const fromFeeds = packages.filter((item) => item.packageId && item.feed && item.state !== "pending-removal");

  return (
    <div className="card mt-6 max-w-4xl space-y-4">
      <h3 className="card-title">Get plugins</h3>
      <p className="text-sm text-muted">A plugin runs with full access to the server. Install only ones you trust.</p>
      {fromFeeds.length > 0 && (
        <ul className="space-y-2" aria-label="Installed from feeds">
          {fromFeeds.map((item) => (
            <Row
              key={item.id}
              feed={item.feed!}
              packageId={item.packageId!}
              title={item.id}
              installed={item}
              onInstalled={onInstalled}
            />
          ))}
        </ul>
      )}
      <Field field={feedField} value={feed} onChange={(value) => setChosen(value as string | null)} />
      {feed && <Available key={feed} feed={feed} packages={packages} onInstalled={onInstalled} />}
    </div>
  );
}
