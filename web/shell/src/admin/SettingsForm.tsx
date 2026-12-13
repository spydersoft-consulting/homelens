import { useId, useState, type FormEvent } from "react";
import { send } from "../api";
import { useResource } from "../useResource";
import { AccountConnection } from "./AccountConnection";

export interface SettingField {
  name: string;
  kind: "text" | "number" | "boolean" | "color" | "choice" | "entity" | "list";
  label: string;
  help: string | null;
  secret: boolean;
  choices: string[] | null;
  items: SettingField[] | null;
  default?: unknown;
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

  const help = field.help && <span className="block text-sm text-slate-400">{field.help}</span>;

  if (field.kind === "boolean") {
    return (
      <label className="flex items-center gap-2">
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

function EntityPicker({ field, value, onChange }: InputProps) {
  const { data } = useResource<{ entities: { id: string; name: string }[] }>("/home-assistant/entities");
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
  const change = (index: number, next: unknown) => onChange(items.map((item, i) => (i === index ? next : item)));

  return (
    <fieldset className="space-y-2">
      <legend>{field.label}</legend>
      {field.help && <p className="text-sm text-slate-400">{field.help}</p>}
      {items.map((item, index) => (
        <div key={index} className="flex flex-wrap items-end gap-3 rounded-xl bg-slate-800 p-3">
          {fields ? (
            fields.map((child) => (
              <Field
                key={child.name}
                field={child}
                value={valueOf(item as Values, child)}
                onChange={(next) => change(index, { ...(item as Values), [child.name]: next })}
              />
            ))
          ) : (
            <input
              className="field max-w-md"
              aria-label={`${field.label} ${index + 1}`}
              value={String(item ?? "")}
              onChange={(e) => change(index, e.target.value)}
            />
          )}
          <button type="button" className="button" onClick={() => onChange(items.filter((_, i) => i !== index))}>
            Remove
          </button>
        </div>
      ))}
      <button type="button" className="button" onClick={() => onChange([...items, fields ? {} : ""])}>
        Add to {field.label.toLowerCase()}
      </button>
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

  if (!fields || !saved) return null;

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
      <form className="mt-3 max-w-3xl space-y-3" onSubmit={(e) => void save(e)}>
        {fields.map((field) => (
          <Field
            key={field.name}
            field={field}
            value={field.name in changes ? changes[field.name] : valueOf(saved, field)}
            onChange={(value) => setChanges((previous) => ({ ...previous, [field.name]: value }))}
          />
        ))}
        <button className="button" disabled={Object.keys(changes).length === 0}>
          Save settings
        </button>
        {message && <p className="text-amber-400">{message}</p>}
      </form>
      {/* Read again after a save, which may have supplied the client. */}
      <AccountConnection key={JSON.stringify(saved)} plugin={plugin} />
    </>
  );
}
