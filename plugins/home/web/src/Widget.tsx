import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Item, List, Note, Panel } from "@spydersoft/homelens-sdk/ui";
import { useState } from "react";
import "./styles.css";

export interface HomeData {
  items: {
    id: string;
    name: string;
    group: string;
    value: string;
    active: boolean;
    canToggle: boolean;
    shared?: boolean;
  }[];
}

export interface HomeOptions {
  groups?: string[];
  entities?: { entity?: string | null; name?: string | null }[];
}

type Props = Pick<WidgetProps<HomeData, HomeOptions>, "data" | "settings" | "interactive" | "act">;

const GROUPS = ["Security", "Climate", "Presence", "Energy", "Media", "Other"];

export default function Widget({ data, settings, interactive, act }: Props) {
  const [message, setMessage] = useState<string>();
  if (!data) return null;

  const wanted = (settings.groups ?? []).map((group) => group.trim().toLowerCase()).filter(Boolean);
  const own = (settings.entities ?? []).filter((chosen) => chosen.entity?.trim());
  const shown = own.length
    ? own.flatMap((chosen) => {
        const item = data.items.find((candidate) => candidate.id === chosen.entity!.trim());
        return item ? [{ ...item, name: chosen.name?.trim() || item.name }] : [];
      })
    : data.items.filter((item) => item.shared !== false);

  const groups = GROUPS.filter((group) => wanted.length === 0 || wanted.includes(group.toLowerCase()))
    .map((group) => ({ group, items: shown.filter((item) => item.group === group) }))
    .filter(({ items }) => items.length);

  const toggle = async (entity: string) => {
    setMessage(undefined);
    try {
      await act("toggle", { entity });
    } catch (error) {
      setMessage((error as Error).message);
    }
  };

  return (
    <Panel className="space-y-4">
      {groups.map(({ group, items }) => (
        <section key={group}>
          <h3 className="text-base text-muted uppercase">{group}</h3>
          <List className="grid grid-cols-[repeat(auto-fill,minmax(14rem,1fr))] gap-x-4 gap-y-1">
            {items.map((item) => {
              const press = interactive && item.canToggle;
              return (
                <Item
                  key={item.id}
                  size="small"
                  title={<span className="block truncate">{item.name}</span>}
                  end={<span className={item.active ? "font-semibold text-warn" : "text-muted"}>{item.value}</span>}
                  boxed={press}
                  pressed={press ? item.active : undefined}
                  onPress={press ? () => void toggle(item.id) : undefined}
                />
              );
            })}
          </List>
        </section>
      ))}
      {message && <Note tone="warn">{message}</Note>}
    </Panel>
  );
}
