import { useEffect, useRef, useState, type PointerEvent } from "react";
import { send } from "../api";
import { at, COLUMNS, fit, freeArea, ROWS, SIZES, spot, type Area, type Layout, type Tile } from "../layout/types";
import { PluginWidget } from "../plugins/PluginWidget";
import { widgetLabel, type PluginInfo } from "../plugins/types";
import { usePluginStates } from "../plugins/usePluginStates";
import { WidgetOptions } from "./WidgetOptions";

type Draft = Omit<Layout, "id"> & { id?: string };

interface Drag {
  /** The widgets in the spot being dragged, which stay together. */
  members: number[];
  resize: boolean;
  x: number;
  y: number;
  tile: Tile;
}

// Kiosk pages are laid out at this size whatever the display.
const SCREEN = { width: 1920, height: 1080 };

const area = (t: Tile) => ({
  gridColumn: `${t.column} / span ${t.width}`,
  gridRow: `${t.row} / span ${t.height}`,
});

/** How far the screen has to shrink to fit the frame it is previewed in. */
function useScale() {
  const frame = useRef<HTMLDivElement>(null);
  const [scale, setScale] = useState(0.5);
  useEffect(() => {
    const element = frame.current!;
    const measure = () => element.clientWidth && setScale(element.clientWidth / SCREEN.width);
    measure();
    if (typeof ResizeObserver === "undefined") return;
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    return () => observer.disconnect();
  }, []);
  return { frame, scale };
}

/**
 * Arranges widgets on a preview of the screen: drag to move, drag the corner to resize, or type the numbers. Widgets
 * dropped on one another share the spot and take turns; they move and resize together, and the selected one is shown.
 */
export function LayoutEditor({
  layout,
  plugins,
  onSaved,
}: {
  layout: Draft;
  plugins: PluginInfo[];
  onSaved: (id?: string) => void;
}) {
  const [draft, setDraft] = useState<Draft>(layout);
  const [selected, setSelected] = useState(0);
  const [drag, setDrag] = useState<Drag>();
  const [message, setMessage] = useState<string>();
  const [settings, setSettings] = useState(!layout.id);

  const widgets = plugins.flatMap((plugin) =>
    plugin.widgets.map((widget) => ({ key: `${plugin.id}/${widget.id}`, plugin, widget: widget.id })),
  );
  const tile = draft.tiles[selected] as Tile | undefined;
  const states = usePluginStates();
  const { frame, scale } = useScale();

  const shown = new Map<string, number>();
  draft.tiles.forEach((t, index) => {
    if (index === selected || !shown.has(spot(t))) shown.set(spot(t), index);
  });

  const mates = (index: number) => draft.tiles.flatMap((t, i) => (spot(t) === spot(draft.tiles[index]) ? [i] : []));

  const place = (members: number[], area: Area) =>
    setDraft((previous) => ({
      ...previous,
      tiles: previous.tiles.map((t, i) => (members.includes(i) ? at(t, area) : t)),
    }));

  // The position applies to everything sharing the spot; anything else, such as options, to the one widget.
  const change = (index: number, next: Tile) => {
    const members = mates(index);
    const fitted = fit(next);
    setDraft((previous) => ({
      ...previous,
      tiles: previous.tiles.map((t, i) => (i === index ? fitted : members.includes(i) ? at(t, fitted) : t)),
    }));
  };

  const start = (event: PointerEvent<HTMLElement>, index: number, resize: boolean) => {
    event.stopPropagation();
    event.currentTarget.setPointerCapture?.(event.pointerId);
    setSelected(index);
    setDrag({ members: mates(index), resize, x: event.clientX, y: event.clientY, tile: draft.tiles[index] });
  };

  const move = (event: PointerEvent<HTMLDivElement>) => {
    if (!drag) return;
    const box = event.currentTarget.getBoundingClientRect();
    const across = Math.round(((event.clientX - drag.x) / box.width) * COLUMNS);
    const down = Math.round(((event.clientY - drag.y) / box.height) * ROWS);
    place(
      drag.members,
      fit(
        drag.resize
          ? {
              ...drag.tile,
              width: Math.min(drag.tile.width + across, COLUMNS - drag.tile.column + 1),
              height: Math.min(drag.tile.height + down, ROWS - drag.tile.row + 1),
            }
          : { ...drag.tile, column: drag.tile.column + across, row: drag.tile.row + down },
      ),
    );
  };

  // The widget whose spot the dragged one is over: the one holding its middle, once it has moved.
  const target = (() => {
    const moving = drag && !drag.resize ? draft.tiles[drag.members[0]] : undefined;
    if (!drag || !moving || spot(moving) === spot(drag.tile)) return undefined;
    const x = moving.column + moving.width / 2;
    const y = moving.row + moving.height / 2;
    return draft.tiles.find(
      (t, i) =>
        !drag.members.includes(i) && x >= t.column && x < t.column + t.width && y >= t.row && y < t.row + t.height,
    );
  })();

  const drop = () => {
    if (drag && target) place(drag.members, target);
    setDrag(undefined);
  };

  const split = (index: number) => {
    const area = freeArea(draft.tiles, draft.tiles[index]);
    if (area) place([index], area);
    setMessage(area ? undefined : "There is no free room. Make something smaller first.");
  };

  // A widget already on the page moves here, keeping its options.
  const share = (key: string, host: Tile) => {
    const index = draft.tiles.findIndex((t) => `${t.plugin}/${t.widget}` === key && spot(t) !== spot(host));
    if (index < 0) return add(key, host);
    setSelected(index);
    place([index], host);
  };

  const add = (key: string, area: Area = { column: 1, row: 1, width: 4, height: 3 }) => {
    const widget = widgets.find((w) => w.key === key);
    if (!widget) return;
    const next = at({ plugin: widget.plugin.id, widget: widget.widget, column: 1, row: 1, width: 1, height: 1 }, area);
    setSelected(draft.tiles.length);
    setDraft({ ...draft, tiles: [...draft.tiles, next] });
  };

  const save = async () => {
    const { name, isDefault, tiles, from, to, pageSeconds, regionSeconds } = draft;
    const body = { name, isDefault, tiles, from: from || null, to: to || null, pageSeconds, regionSeconds };
    if (!body.from && !body.to) {
      delete (body as Partial<typeof body>).from;
      delete (body as Partial<typeof body>).to;
    }
    try {
      const response = await send(draft.id ? "PUT" : "POST", draft.id ? `/layouts/${draft.id}` : "/layouts", body);
      const saved = (await response.json()) as Layout;
      setDraft(saved);
      setMessage("Saved. Screens pick it up within half a minute.");
      onSaved(saved.id);
    } catch (error) {
      setMessage((error as Error).message);
    }
  };

  const remove = async () => {
    if (!draft.id || !confirm(`Delete the layout ${draft.name}?`)) return;
    await send("DELETE", `/layouts/${draft.id}`);
    onSaved();
  };

  const name = (t: Tile) => {
    const plugin = plugins.find((p) => p.id === t.plugin);
    return plugin ? widgetLabel(plugin, t.widget) : t.plugin;
  };

  return (
    <div className="mt-4 space-y-3">
      <div className="flex flex-wrap items-center gap-2">
        <span className="label mr-1">Add</span>
        {widgets.map((w) => (
          <button
            key={w.key}
            className="button button-quiet"
            aria-label={`Add ${widgetLabel(w.plugin, w.widget)}`}
            onClick={() => add(w.key)}
          >
            + {widgetLabel(w.plugin, w.widget)}
          </button>
        ))}
        <div className="ml-auto flex items-center gap-2">
          {message && <p className="text-warn">{message}</p>}
          <button className="button" aria-expanded={settings} onClick={() => setSettings(!settings)}>
            Page settings
          </button>
          <button className="button button-primary" onClick={() => void save()}>
            Save layout
          </button>
        </div>
      </div>
      <div className={settings ? "card flex flex-wrap items-end gap-3" : "hidden"}>
        <label>
          Layout name
          <input
            className="field"
            maxLength={60}
            value={draft.name}
            onChange={(e) => setDraft({ ...draft, name: e.target.value })}
          />
        </label>
        <label className="check">
          <input
            type="checkbox"
            checked={draft.isDefault}
            onChange={(e) => setDraft({ ...draft, isDefault: e.target.checked })}
          />
          Default for every screen
        </label>
        {(["from", "to"] as const).map((field) => (
          <label key={field}>
            {field === "from" ? "Only from" : "Until"}
            <input
              className="field w-36"
              type="time"
              value={draft[field] ?? ""}
              onChange={(e) => setDraft({ ...draft, [field]: e.target.value || null })}
            />
          </label>
        ))}
        {(["pageSeconds", "regionSeconds"] as const).map((field) => (
          <label key={field}>
            {field === "pageSeconds" ? "Page seconds" : "Turn seconds"}
            <input
              className="field w-28"
              type="number"
              value={draft[field] ?? (field === "pageSeconds" ? 30 : 10)}
              onChange={(e) => setDraft({ ...draft, [field]: Number(e.target.value) })}
            />
          </label>
        ))}
        {draft.id && (
          <button className="button button-danger ml-auto" onClick={() => void remove()}>
            Delete layout
          </button>
        )}
      </div>
      <div className="lg:flex lg:items-start lg:gap-4">
        <div className="min-w-0 flex-1 space-y-2">
          <p className="text-sm text-muted">
            Drag to move, drag the corner to resize. Drop one widget on another to have them take turns.
          </p>
          <div ref={frame} className="relative aspect-video overflow-hidden rounded-2xl bg-canvas ring-1 ring-raised">
            <div className="absolute top-0 left-0 origin-top-left" style={{ ...SCREEN, transform: `scale(${scale})` }}>
              <div
                className="grid h-full touch-none grid-cols-12 grid-rows-8 select-none"
                onPointerMove={move}
                onPointerUp={drop}
                onPointerCancel={() => setDrag(undefined)}
              >
                {draft.tiles.map((t, index) => {
                  const plugin = plugins.find((p) => p.id === t.plugin);
                  const widget = plugin?.widgets.find((w) => w.id === t.widget);
                  return (
                    plugin &&
                    widget && (
                      <PluginWidget
                        key={`${index}/${t.plugin}/${t.widget}`}
                        plugin={plugin}
                        widget={widget}
                        state={states[t.plugin]}
                        animation="none"
                        interactive={false}
                        settings={t.options}
                        scale={(t.scale ?? 100) / 100}
                        className={shown.get(spot(t)) === index ? "bg-surface" : "hidden"}
                        style={area(t)}
                      />
                    )
                  );
                })}
                {draft.tiles.map(
                  (t, index) =>
                    shown.get(spot(t)) === index && (
                      <div
                        key={index}
                        data-testid="tile"
                        className={`group relative z-10 min-h-0 cursor-move border-4 ${
                          target && spot(t) === spot(target)
                            ? "border-dashed border-good"
                            : index === selected
                              ? "border-accent"
                              : "border-raised"
                        }`}
                        style={area(t)}
                        onPointerDown={(e) => start(e, index, false)}
                      >
                        {/* Only on the selected or pointed-at widget, so that the rest look as they will. */}
                        <span
                          className={`absolute top-0 left-1/2 -translate-x-1/2 rounded-b-lg bg-raised px-3 text-2xl whitespace-nowrap ${index === selected ? "" : "opacity-0 group-hover:opacity-100"}`}
                        >
                          {mates(index)
                            .map((i) => name(draft.tiles[i]))
                            .join(" ⟳ ")}
                        </span>
                        <span
                          aria-hidden="true"
                          className="absolute right-0 bottom-0 h-12 w-12 cursor-nwse-resize rounded-tl-2xl bg-muted"
                          onPointerDown={(e) => start(e, index, true)}
                        />
                      </div>
                    ),
                )}
              </div>
            </div>
          </div>
        </div>
        <aside className="card mt-4 space-y-4 lg:mt-0 lg:w-72 lg:shrink-0">
          {!tile && <p className="text-muted">Add a widget, or select one on the preview.</p>}
          {tile && (
            <>
              <h3 className="card-title">{name(tile)}</h3>
              {mates(selected).length > 1 && (
                <div className="flex flex-wrap gap-2" role="group" aria-label="Widgets in this spot">
                  {mates(selected).map((i) => (
                    <button key={i} className="button" aria-pressed={i === selected} onClick={() => setSelected(i)}>
                      {name(draft.tiles[i])}
                    </button>
                  ))}
                </div>
              )}
              <WidgetOptions
                key={`${selected}/${tile.plugin}`}
                plugin={tile.plugin}
                values={tile.options ?? {}}
                onChange={(options) => change(selected, { ...tile, options })}
              />
              <label className="block">
                Size
                <select
                  className="field"
                  value={tile.scale ?? 100}
                  onChange={(e) => {
                    const scale = Number(e.target.value);
                    change(selected, { ...tile, scale: scale === 100 ? undefined : scale });
                  }}
                >
                  {SIZES.map((size) => (
                    <option key={size} value={size}>
                      {size}%
                    </option>
                  ))}
                </select>
              </label>
              <label className="block">
                Take turns with
                <select className="field" value="" onChange={(e) => share(e.target.value, tile)}>
                  <option value="">Choose…</option>
                  {widgets.map((w) => (
                    <option key={w.key} value={w.key}>
                      {widgetLabel(w.plugin, w.widget)}
                    </option>
                  ))}
                </select>
              </label>
              {mates(selected).length > 1 && (
                <button className="button" onClick={() => split(selected)}>
                  Give it its own spot
                </button>
              )}
              <details>
                <summary className="cursor-pointer text-muted">Exact position</summary>
                <div className="mt-2 grid grid-cols-2 gap-2">
                  {(["column", "row", "width", "height"] as const).map((field) => (
                    <label key={field} className="capitalize">
                      {field}
                      <input
                        className="field"
                        type="number"
                        min={1}
                        max={field === "column" || field === "width" ? COLUMNS : ROWS}
                        value={tile[field]}
                        onChange={(e) => change(selected, { ...tile, [field]: Number(e.target.value) || 1 })}
                      />
                    </label>
                  ))}
                </div>
              </details>
              <button
                className="button button-danger w-full"
                onClick={() => {
                  setDraft({ ...draft, tiles: draft.tiles.filter((_, i) => i !== selected) });
                  setSelected(0);
                }}
              >
                Remove widget
              </button>
            </>
          )}
        </aside>
      </div>
    </div>
  );
}
