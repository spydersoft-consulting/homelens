import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { useState } from "react";
import "./styles.css";

export interface HomeData {
  items: { id: string; name: string; group: string; value: string; active: boolean; canToggle: boolean }[];
}

type Props = Pick<WidgetProps<HomeData, { groups?: string[] }>, "data" | "settings" | "interactive" | "act">;

const GROUPS = ["Security", "Climate", "Presence", "Energy", "Media", "Other"];

export default function Widget({ data, settings, interactive, act }: Props) {
  const [message, setMessage] = useState<string>();
  if (!data) return null;

  const wanted = (settings.groups ?? []).map((group) => group.trim().toLowerCase()).filter(Boolean);
  const groups = GROUPS.filter((group) => wanted.length === 0 || wanted.includes(group.toLowerCase()))
    .map((group) => ({ group, items: data.items.filter((item) => item.group === group) }))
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
    <div className="space-y-4">
      {groups.map(({ group, items }) => (
        <section key={group}>
          <h3 className="text-base uppercase opacity-50">{group}</h3>
          <ul className="grid grid-cols-[repeat(auto-fill,minmax(14rem,1fr))] gap-x-4 gap-y-1">
            {items.map((item) => {
              const content = (
                <span className="flex items-baseline justify-between gap-3 text-xl">
                  <span className="truncate">{item.name}</span>
                  <span className={item.active ? "shrink-0 font-semibold text-amber-300" : "shrink-0 opacity-70"}>
                    {item.value}
                  </span>
                </span>
              );
              return (
                <li key={item.id}>
                  {interactive && item.canToggle ? (
                    <button
                      className="block w-full rounded-lg bg-slate-800 px-3 py-2 text-left"
                      aria-pressed={item.active}
                      onClick={() => void toggle(item.id)}
                    >
                      {content}
                    </button>
                  ) : (
                    <div className="py-1">{content}</div>
                  )}
                </li>
              );
            })}
          </ul>
        </section>
      ))}
      {message && <p className="text-lg text-amber-400">{message}</p>}
    </div>
  );
}
