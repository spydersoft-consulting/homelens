import { useResource } from "../useResource";
import { Field, type SettingField } from "./SettingsForm";

interface Props {
  plugin: string;
  values: Record<string, unknown>;
  onChange: (values: Record<string, unknown> | undefined) => void;
}

/** What differs for one placed widget. An option left alone follows the plugin's settings. */
export function WidgetOptions({ plugin, values, onChange }: Props) {
  const { data: fields } = useResource<SettingField[]>(`/plugins/${plugin}/settings/widget`);

  const change = (name: string, value: unknown) => {
    const next = { ...values, [name]: value };
    if (value === null || (Array.isArray(value) && value.length === 0)) delete next[name];
    onChange(Object.keys(next).length ? next : undefined);
  };

  return fields?.map((field) => (
    <Field
      key={field.name}
      field={field}
      value={values[field.name] ?? field.default ?? undefined}
      onChange={(value) => change(field.name, value)}
    />
  ));
}
