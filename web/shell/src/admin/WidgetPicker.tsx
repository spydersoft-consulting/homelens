import { useEffect, useId, useRef, useState, type FocusEvent, type KeyboardEvent, type ReactNode } from "react";
import { widgetLabel, type PluginInfo, type WidgetInfo } from "../plugins/types";

const keyOf = (plugin: PluginInfo, widget: WidgetInfo) => `${plugin.id}/${widget.id}`;

/** A button that opens the widgets to choose from, grouped by plugin and searchable. */
export function WidgetPicker({
  plugins,
  onPick,
  floating = false,
  className = "button",
  children,
}: {
  plugins: PluginInfo[];
  onPick: (key: string) => void;
  /** Lies over what follows, as wide as the nearest positioned ancestor allows, instead of pushing it down. */
  floating?: boolean;
  className?: string;
  children: ReactNode;
}) {
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState("");
  const root = useRef<HTMLDivElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const field = useRef<HTMLInputElement>(null);
  const id = useId();

  useEffect(() => {
    if (!open) return;
    // Focusing on a touch screen would bring the keyboard up over the list.
    if (!window.matchMedia?.("(pointer: coarse)").matches) field.current?.focus();
    const outside = (event: Event) => {
      if (!root.current?.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener("pointerdown", outside);
    return () => document.removeEventListener("pointerdown", outside);
  }, [open]);

  const words = search.toLowerCase().split(/\s+/).filter(Boolean);
  const matches = plugins
    .map((plugin) => ({
      plugin,
      widgets: plugin.widgets.filter((widget) => {
        const text = `${widgetLabel(plugin, widget.id)} ${widget.description ?? ""}`.toLowerCase();
        return words.every((word) => text.includes(word));
      }),
    }))
    .filter((group) => group.widgets.length > 0);
  const singles = matches.filter((group) => group.plugin.widgets.length < 2);
  const groups = matches.filter((group) => group.plugin.widgets.length > 1);
  const shown = [...singles, ...groups].flatMap(({ plugin, widgets }) => widgets.map((widget) => ({ plugin, widget })));
  // A match by name comes before one found only in a description.
  const first =
    shown.find(({ plugin, widget }) => {
      const label = widgetLabel(plugin, widget.id).toLowerCase();
      return words.every((word) => label.includes(word));
    }) ?? shown[0];

  const close = () => {
    setOpen(false);
    trigger.current?.focus();
  };

  const pick = (key: string) => {
    close();
    onPick(key);
  };

  const keyDown = (event: KeyboardEvent) => {
    if (open && event.key === "Escape") {
      event.preventDefault();
      close();
    }
  };

  // Tapping a button does not focus it on iPadOS, so only focus that has gone somewhere else counts.
  const blur = (event: FocusEvent) => {
    if (event.relatedTarget && !root.current?.contains(event.relatedTarget)) setOpen(false);
  };

  const option = (plugin: PluginInfo, widget: WidgetInfo, text: string) => (
    <li key={widget.id}>
      <button
        type="button"
        className="button button-quiet h-full w-full flex-col items-start justify-start gap-0 text-left"
        aria-label={widgetLabel(plugin, widget.id)}
        aria-describedby={widget.description ? `${id}-${keyOf(plugin, widget)}` : undefined}
        onClick={() => pick(keyOf(plugin, widget))}
      >
        {text}
        {widget.description && (
          <span id={`${id}-${keyOf(plugin, widget)}`} className="text-sm font-normal text-muted">
            {widget.description}
          </span>
        )}
      </button>
    </li>
  );

  const columns = floating ? "grid grid-cols-2 gap-2 sm:grid-cols-3" : "grid gap-2";

  return (
    <div ref={root} onKeyDown={keyDown} onBlur={blur}>
      <button
        ref={trigger}
        type="button"
        className={className}
        aria-expanded={open}
        aria-controls={open ? id : undefined}
        onClick={() => {
          setSearch("");
          setOpen(!open);
        }}
      >
        {children}
      </button>
      {open && (
        <div
          id={id}
          className={
            floating
              ? "absolute top-full left-0 z-20 mt-2 max-h-[60vh] w-full max-w-xl space-y-3 overflow-y-auto rounded-2xl bg-surface p-3 shadow-2xl ring-1 ring-raised"
              : "mt-2 max-h-[50vh] space-y-3 overflow-y-auto p-1"
          }
        >
          <input
            ref={field}
            type="search"
            className="field mt-0"
            aria-label="Search widgets"
            placeholder="Search widgets"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            onKeyDown={(e) => {
              if (e.key !== "Enter" || !first) return;
              e.preventDefault();
              pick(keyOf(first.plugin, first.widget));
            }}
          />
          {singles.length > 0 && (
            <ul className={columns}>
              {singles.flatMap(({ plugin, widgets }) => widgets.map((widget) => option(plugin, widget, plugin.name)))}
            </ul>
          )}
          {groups.map(({ plugin, widgets }) => (
            <section key={plugin.id} aria-labelledby={`${id}-${plugin.id}`}>
              <h4 id={`${id}-${plugin.id}`} className="label mb-1">
                {plugin.name}
              </h4>
              <ul className={columns}>{widgets.map((widget) => option(plugin, widget, widget.name || widget.id))}</ul>
            </section>
          ))}
          {!first && <p className="text-muted">No widgets match.</p>}
        </div>
      )}
    </div>
  );
}
