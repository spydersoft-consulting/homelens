import { useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { useResource } from "../useResource";

export interface Entities {
  entities: { id: string; name: string; room?: string | null; minor?: boolean }[];
  error: string | null;
}

// More than this is found by searching or filtering.
const SHOWN = 200;
const NO_ROOM = "No room";

const domainOf = (id: string) => id.split(".")[0];
const sorted = (values: string[]) => [...new Set(values)].sort((a, b) => a.localeCompare(b));

interface Props {
  chosen: unknown[];
  onToggle: (id: string) => void;
  onClose: () => void;
}

export function EntityBrowser({ chosen, onToggle, onClose }: Props) {
  const { data } = useResource<Entities>("/home-assistant/entities");
  const [search, setSearch] = useState("");
  const [room, setRoom] = useState("");
  const [domain, setDomain] = useState("");
  const [minor, setMinor] = useState(false);
  const [onlyChosen, setOnlyChosen] = useState(false);
  const dialog = useRef<HTMLDivElement>(null);
  const close = useRef(onClose);
  close.current = onClose;

  useEffect(() => {
    const opener = document.activeElement as HTMLElement | null;
    const escape = (event: KeyboardEvent) => event.key === "Escape" && close.current();
    dialog.current?.focus();
    document.addEventListener("keydown", escape);
    return () => {
      document.removeEventListener("keydown", escape);
      opener?.focus();
    };
  }, []);

  const entities = data?.entities ?? [];
  const roomOf = (entity: Entities["entities"][number]) => entity.room ?? NO_ROOM;
  const rooms = sorted(entities.flatMap((entity) => entity.room ?? []));
  const words = search.trim().toLowerCase().split(/\s+/);
  const matches = entities.filter(
    (entity) =>
      (!domain || domainOf(entity.id) === domain) &&
      (!room || roomOf(entity) === room) &&
      (!onlyChosen || chosen.includes(entity.id)) &&
      (minor || onlyChosen || !entity.minor || chosen.includes(entity.id)) &&
      words.every((word) => `${entity.name} ${entity.id} ${entity.room ?? ""}`.toLowerCase().includes(word)),
  );
  const groups = rooms.length ? [...rooms, NO_ROOM] : [NO_ROOM];
  const shown = groups.flatMap((group) => matches.filter((entity) => roomOf(entity) === group)).slice(0, SHOWN);

  return createPortal(
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4">
      <div
        ref={dialog}
        role="dialog"
        aria-modal="true"
        aria-label="Choose entities"
        tabIndex={-1}
        className="flex h-full max-h-[52rem] w-full max-w-5xl flex-col gap-3 rounded-2xl bg-surface p-5 text-ink ring-1 ring-raised outline-none"
      >
        <h2 className="card-title">Choose entities</h2>
        {!data ? (
          <p className="flex-1 text-muted">Asking Home Assistant…</p>
        ) : !entities.length ? (
          <p className="flex-1 text-warn">{data.error ?? "Connect Home Assistant under Connections."}</p>
        ) : (
          <>
            <div className="flex flex-wrap items-center gap-2">
              <input
                className="field mt-0 min-w-48 flex-1"
                aria-label="Search entities"
                placeholder="Search by name, room or ID"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                onKeyDown={(e) => e.key === "Enter" && e.preventDefault()}
              />
              {rooms.length > 0 && (
                <select
                  className="field mt-0 w-auto"
                  aria-label="Room"
                  value={room}
                  onChange={(e) => setRoom(e.target.value)}
                >
                  <option value="">All rooms</option>
                  {[...rooms, NO_ROOM].map((name) => (
                    <option key={name}>{name}</option>
                  ))}
                </select>
              )}
              <select
                className="field mt-0 w-auto"
                aria-label="Kind"
                value={domain}
                onChange={(e) => setDomain(e.target.value)}
              >
                <option value="">All kinds</option>
                {sorted(entities.map((entity) => domainOf(entity.id))).map((kind) => (
                  <option key={kind} value={kind}>
                    {kind.replaceAll("_", " ")}
                  </option>
                ))}
              </select>
              <label className="check">
                <input type="checkbox" checked={onlyChosen} onChange={(e) => setOnlyChosen(e.target.checked)} />
                Only chosen
              </label>
              {entities.some((entity) => entity.minor) && (
                <label className="check">
                  <input type="checkbox" checked={minor} onChange={(e) => setMinor(e.target.checked)} />
                  Include diagnostic and hidden
                </label>
              )}
            </div>
            <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain">
              {groups.map((group) => {
                const inside = shown.filter((entity) => roomOf(entity) === group);
                if (!inside.length) return null;
                return (
                  <section key={group} aria-label={group}>
                    {rooms.length > 0 && <h3 className="label sticky top-0 bg-surface py-2">{group}</h3>}
                    <ul className="grid gap-2 p-0.5 sm:grid-cols-2 lg:grid-cols-3">
                      {inside.map((entity) => (
                        <li key={entity.id} className="min-w-0">
                          <label className="check h-full" title={entity.id}>
                            <input
                              type="checkbox"
                              className="shrink-0"
                              checked={chosen.includes(entity.id)}
                              onChange={() => onToggle(entity.id)}
                            />
                            <span className="min-w-0">
                              <span className="line-clamp-2 break-words">{entity.name}</span>
                              <span className="block truncate text-xs text-muted">{entity.id}</span>
                            </span>
                          </label>
                        </li>
                      ))}
                    </ul>
                  </section>
                );
              })}
              {!matches.length && <p className="text-muted">Nothing matches.</p>}
            </div>
          </>
        )}
        <div className="flex items-center justify-between gap-3">
          <p className="text-sm text-muted">
            {chosen.length} chosen
            {matches.length > SHOWN && ` · showing ${SHOWN} of ${matches.length}, search or filter to narrow them`}
          </p>
          <button type="button" className="button button-primary" onClick={onClose}>
            Done
          </button>
        </div>
      </div>
    </div>,
    document.body,
  );
}
