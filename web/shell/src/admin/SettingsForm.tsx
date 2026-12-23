import { useId, useState, type FormEvent } from "react";
import { send } from "../api";
import { useResource } from "../useResource";
import { ConnectionForm, type Connections } from "./ConnectionForm";

export interface SettingField {
  name: string;
  kind: "text" | "number" | "boolean" | "color" | "choice" | "entity" | "connection" | "list";
  label: string;
  help: string | null;
  secret: boolean;
  choices: string[] | null;
  items: SettingField[] | null;
  default?: unknown;
  group?: string | null;
}

type Values = Record<string, unknown>;

const isSet = (value: unknown) => typeof value === "object" && value !== null && "set" in value;

interface InputProps {
  field: SettingField;
  value: unknown;
  onChange: (value: unknown) => void;
}

// What was saved or typed, else what the plugin uses when nothing is.
const valueOf = (values: Values, field: SettingField) =>
  field.name in values ? values[field.name] : (field.default ?? undefined);

export function Field({ field, value, onChange }: InputProps) {
  if (field.kind === "list") return <List field={field} value={value} onChange={onChange} />;

  if (field.kind === "connection") return <ConnectionPicker field={field} value={value} onChange={onChange} />;

  const help = field.help && <span className="hint">{field.help}</span>;

  if (field.kind === "boolean") {
    return (
      <label className="flex flex-wrap items-center gap-2">
        <input type="checkbox" checked={value === true} onChange={(e) => onChange(e.target.checked)} />
        {field.label}
        {help}
      </label>
    );
  }

  if (field.kind === "entity") {
    return <EntityPicker field={field} value={value} onChange={onChange} />;
  }

  return (
    <label className="block">
      {field.label}
      {field.kind === "choice" ? (
        <select className="field" value={String(value ?? "")} onChange={(e) => onChange(e.target.value || null)}>
          {(field.default ?? null) === null && <option value="">Default</option>}
          {field.choices?.map((choice) => (
            <option key={choice}>{choice}</option>
          ))}
        </select>
      ) : field.kind === "color" ? (
        <input
          className="ml-2 h-10 w-16 align-middle"
          type="color"
          value={typeof value === "string" ? value : "#ffffff"}
          onChange={(e) => onChange(e.target.value)}
        />
      ) : (
        <input
          className="field"
          type={field.secret ? "password" : field.kind === "number" ? "number" : "text"}
          step="any"
          autoComplete="off"
          placeholder={isSet(value) ? "Saved. Type to replace it." : ""}
          value={typeof value === "string" || typeof value === "number" ? value : ""}
          onChange={(e) => {
            const text = e.target.value;
            onChange(text === "" ? null : field.kind === "number" ? Number(text) : text);
          }}
        />
      )}
      {help}
    </label>
  );
}

function ConnectionPicker({ field, value, onChange }: InputProps) {
  const { data, reload } = useResource<Connections>("/connections");
  const [adding, setAdding] = useState(false);
  const [picked, setPicked] = useState<string>();
  const id = useId();
  const types = (field.choices ?? []).flatMap((choice) => data?.types.filter((t) => t.id === choice) ?? []);
  const type = types.find((candidate) => candidate.id === picked) ?? types[0];

  if (!data || !type) return null;

  return (
    <div>
      <label htmlFor={id}>{field.label}</label>
      <div className="flex items-end gap-2">
        <select
          id={id}
          className="field"
          value={String(value ?? "")}
          onChange={(e) => onChange(e.target.value || null)}
        >
          <option value="">None</option>
          {data.connections
            .filter((connection) => types.some((t) => t.id === connection.type))
            .map((connection) => (
              <option key={connection.id} value={connection.id}>
                {connection.name}
              </option>
            ))}
        </select>
        <button type="button" className="button shrink-0" aria-expanded={adding} onClick={() => setAdding(!adding)}>
          New connection
        </button>
      </div>
      {field.help && <span className="hint">{field.help}</span>}
      {data.connections.some(
        (c) => c.id === value && !c.connected && types.some((t) => t.id === c.type && t.redirectUri),
      ) && <span className="block text-sm text-warn">Connect this account under Connections.</span>}
      {adding && (
        <div className="mt-2 rounded-xl p-3 ring-1 ring-raised">
          {types.length > 1 && (
            <label className="mb-2 block">
              Kind of connection
              <select className="field" value={type.id} onChange={(e) => setPicked(e.target.value)}>
                {types.map((candidate) => (
                  <option key={candidate.id} value={candidate.id}>
                    {candidate.name}
                  </option>
                ))}
              </select>
            </label>
          )}
          <ConnectionForm
            key={type.id}
            type={type}
            onSaved={(saved) => {
              setAdding(false);
              reload();
              onChange(saved);
            }}
          />
        </div>
      )}
    </div>
  );
}

interface Entities {
  entities: { id: string; name: string }[];
  error: string | null;
}

// More than this is found by searching.
const SHOWN = 100;

function EntityBrowser({ chosen, onToggle }: { chosen: unknown[]; onToggle: (id: string) => void }) {
  const { data } = useResource<Entities>("/home-assistant/entities");
  const [search, setSearch] = useState("");
  const [domain, setDomain] = useState("");

  if (!data) return <p className="text-sm text-muted">Asking Home Assistant…</p>;
  if (!data.entities.length) {
    return <p className="text-sm text-warn">{data.error ?? "Connect Home Assistant under Connections."}</p>;
  }

  const domainOf = (id: string) => id.split(".")[0];
  const words = search.trim().toLowerCase().split(/\s+/);
  const matches = data.entities.filter(
    (entity) =>
      (!domain || domainOf(entity.id) === domain) &&
      words.every((word) => `${entity.name} ${entity.id}`.toLowerCase().includes(word)),
  );

  return (
    <div className="space-y-2 rounded-xl p-3 ring-1 ring-raised">
      <div className="flex flex-wrap gap-2">
        <input
          className="field min-w-0 flex-1"
          aria-label="Search entities"
          placeholder="Search"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          onKeyDown={(e) => e.key === "Enter" && e.preventDefault()}
        />
        <select className="field w-auto" aria-label="Kind" value={domain} onChange={(e) => setDomain(e.target.value)}>
          <option value="">All kinds</option>
          {[...new Set(data.entities.map((entity) => domainOf(entity.id)))].sort().map((kind) => (
            <option key={kind}>{kind}</option>
          ))}
        </select>
      </div>
      <ul className="max-h-80 overflow-y-auto">
        {matches.slice(0, SHOWN).map((entity) => (
          <li key={entity.id}>
            <label className="flex cursor-pointer items-center gap-2 py-1">
              <input type="checkbox" checked={chosen.includes(entity.id)} onChange={() => onToggle(entity.id)} />
              <span className="min-w-0">
                <span className="block truncate">{entity.name}</span>
                <span className="block truncate text-xs text-muted">{entity.id}</span>
              </span>
            </label>
          </li>
        ))}
      </ul>
      <p className="text-sm text-muted">
        {matches.length > SHOWN
          ? `First ${SHOWN} of ${matches.length}. Search to narrow them.`
          : `${matches.length} shown`}
      </p>
    </div>
  );
}

function EntityPicker({ field, value, onChange }: InputProps) {
  const { data } = useResource<Entities>("/home-assistant/entities");
  const options = useId();

  return (
    <label className="block">
      {field.label}
      <input
        className="field"
        list={options}
        autoComplete="off"
        value={typeof value === "string" ? value : ""}
        onChange={(e) => onChange(e.target.value || null)}
      />
      <datalist id={options}>
        {data?.entities.map((entity) => (
          <option key={entity.id} value={entity.id}>
            {entity.name}
          </option>
        ))}
      </datalist>
    </label>
  );
}

function List({ field, value, onChange }: InputProps) {
  const items = Array.isArray(value) ? (value as unknown[]) : [];
  const fields = field.items;
  const [open, setOpen] = useState<number[]>(items.length === 1 ? [0] : []);
  const change = (index: number, next: unknown) => onChange(items.map((item, i) => (i === index ? next : item)));
  const remove = (index: number) => {
    setOpen(open.filter((i) => i !== index).map((i) => (i > index ? i - 1 : i)));
    onChange(items.filter((_, i) => i !== index));
  };
  const add = () => {
    setOpen([...open, items.length]);
    onChange([...items, fields ? {} : ""]);
  };
  const entity = fields?.find((child) => child.kind === "entity");
  const [browsing, setBrowsing] = useState(false);
  const chosen = entity ? items.map((item) => (item as Values)[entity.name]) : [];
  const pick = (id: string) => {
    const index = chosen.indexOf(id);
    if (index < 0) onChange([...items, { [entity!.name]: id }]);
    else remove(index);
  };
  const toggle = (index: number) => setOpen(open.includes(index) ? open.filter((i) => i !== index) : [...open, index]);
  const title = (item: Values, index: number) => {
    const named = fields?.find(
      (child) =>
        child.kind !== "color" && child.kind !== "connection" && !child.secret && typeof item[child.name] === "string",
    );
    return (named && (item[named.name] as string)) || `${field.label} ${index + 1}`;
  };
  const removeButton = (index: number) => (
    <button type="button" className="button button-danger" onClick={() => remove(index)}>
      Remove
    </button>
  );

  return (
    <fieldset className="space-y-2">
      <legend className="card-title mb-2">{field.label}</legend>
      {field.help && <p className="text-sm text-muted">{field.help}</p>}
      {items.map((item, index) =>
        fields ? (
          <div key={index} className="rounded-xl ring-1 ring-raised">
            <button
              type="button"
              className="disclosure"
              aria-expanded={open.includes(index)}
              onClick={() => toggle(index)}
            >
              {title(item as Values, index)}
              <span aria-hidden className="text-muted">
                {open.includes(index) ? "▾" : "▸"}
              </span>
            </button>
            {open.includes(index) && (
              <div className="grid gap-3 border-t border-raised p-3 sm:grid-cols-2">
                {fields.map((child) => (
                  <div key={child.name} className={child.kind === "connection" ? "sm:col-span-2" : undefined}>
                    <Field
                      field={child}
                      value={valueOf(item as Values, child)}
                      onChange={(next) => change(index, { ...(item as Values), [child.name]: next })}
                    />
                  </div>
                ))}
                <div className="sm:col-span-2">{removeButton(index)}</div>
              </div>
            )}
          </div>
        ) : (
          <div key={index} className="flex max-w-md items-end gap-2">
            <input
              className="field"
              aria-label={`${field.label} ${index + 1}`}
              value={String(item ?? "")}
              onChange={(e) => change(index, e.target.value)}
            />
            {removeButton(index)}
          </div>
        ),
      )}
      <div className="flex flex-wrap gap-2">
        {entity && (
          <button type="button" className="button" aria-expanded={browsing} onClick={() => setBrowsing(!browsing)}>
            Browse Home Assistant
          </button>
        )}
        <button type="button" className="button button-quiet" onClick={add}>
          Add to {field.label.toLowerCase()}
        </button>
      </div>
      {browsing && <EntityBrowser chosen={chosen} onToggle={pick} />}
    </fieldset>
  );
}

/** A plugin's settings, drawn from their description. Only what was changed is saved. */
export function SettingsForm({ plugin }: { plugin: string }) {
  const path = `/plugins/${plugin}/settings`;
  const { data: fields } = useResource<SettingField[]>(`${path}/schema`);
  const { data: saved, reload } = useResource<Values>(path);
  const [changes, setChanges] = useState<Values>({});
  const [message, setMessage] = useState<string>();
  const [tab, setTab] = useState<string>();

  if (!fields || !saved) return null;

  const groups = [...new Set(fields.map((field) => field.group ?? "General"))];
  const group = tab ?? groups[0];

  const save = async (event: FormEvent) => {
    event.preventDefault();
    try {
      await send("PUT", path, changes);
      setMessage("Saved.");
      // The saved values are read back first, so the form never shows the old ones.
      reload();
      setChanges({});
    } catch (error) {
      setMessage((error as Error).message);
    }
  };

  return (
    <>
      {groups.length > 1 && (
        <div role="tablist" className="mt-3 flex flex-wrap gap-1 border-b border-raised">
          {groups.map((name) => (
            <button
              key={name}
              type="button"
              role="tab"
              aria-selected={name === group}
              className={`-mb-px cursor-pointer border-b-2 px-4 py-2 ${name === group ? "border-accent font-medium" : "border-transparent text-muted hover:text-ink"}`}
              onClick={() => setTab(name)}
            >
              {name}
            </button>
          ))}
        </div>
      )}
      <form className="mt-4 max-w-3xl space-y-4" onSubmit={(e) => void save(e)}>
        {fields
          .filter((field) => (field.group ?? "General") === group)
          .map((field) => (
            <Field
              key={field.name}
              field={field}
              value={field.name in changes ? changes[field.name] : valueOf(saved, field)}
              onChange={(value) => setChanges((previous) => ({ ...previous, [field.name]: value }))}
            />
          ))}
        <button className="button button-primary" disabled={Object.keys(changes).length === 0}>
          Save settings
        </button>
        {message && <p className="text-warn">{message}</p>}
      </form>
    </>
  );
}
