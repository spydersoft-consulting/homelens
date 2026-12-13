import { useState, type PointerEvent } from "react";
import { send } from "../api";
import { COLUMNS, fit, ROWS, type Layout, type Tile } from "../layout/types";
import type { PluginInfo } from "../plugins/types";
import { WidgetOptions } from "./WidgetOptions";

type Draft = Omit<Layout, "id"> & { id?: string };

interface Drag {
  index: number;
  resize: boolean;
  x: number;
  y: number;
  tile: Tile;
}

/** Arranges widgets on the grid: drag to move, drag the corner to resize, or type the numbers. */
export function LayoutEditor({
  layout,
  plugins,
  onSaved,
}: {
  layout: Draft;
  plugins: PluginInfo[];
  onSaved: () => void;
}) {
  const [draft, setDraft] = useState<Draft>(layout);
  const [selected, setSelected] = useState(0);
  const [drag, setDrag] = useState<Drag>();
  const [message, setMessage] = useState<string>();

  const widgets = plugins.flatMap((plugin) =>
    plugin.widgets.map((widget) => ({ key: `${plugin.id}/${widget.id}`, plugin, widget: widget.id })),
  );
  const tile = draft.tiles[selected] as Tile | undefined;

  const change = (index: number, next: Tile) =>
    setDraft((previous) => ({
      ...previous,
      tiles: previous.tiles.map((t, i) => (i === index ? fit(next) : t)),
    }));

  const start = (event: PointerEvent<HTMLElement>, index: number, resize: boolean) => {
    event.stopPropagation();
    event.currentTarget.setPointerCapture?.(event.pointerId);
    setSelected(index);
    setDrag({ index, resize, x: event.clientX, y: event.clientY, tile: draft.tiles[index] });
  };

  const move = (event: PointerEvent<HTMLDivElement>) => {
    if (!drag) return;
    const box = event.currentTarget.getBoundingClientRect();
    const across = Math.round(((event.clientX - drag.x) / box.width) * COLUMNS);
    const down = Math.round(((event.clientY - drag.y) / box.height) * ROWS);
    change(
      drag.index,
      drag.resize
        ? {
            ...drag.tile,
            width: Math.min(drag.tile.width + across, COLUMNS - drag.tile.column + 1),
            height: Math.min(drag.tile.height + down, ROWS - drag.tile.row + 1),
          }
        : { ...drag.tile, column: drag.tile.column + across, row: drag.tile.row + down },
    );
  };

  const add = (key: string, at = { column: 1, row: 1, width: 4, height: 3 }) => {
    const widget = widgets.find((w) => w.key === key);
    if (!widget) return;
    const { column, row, width, height } = at;
    const next = { plugin: widget.plugin.id, widget: widget.widget, column, row, width, height };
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
      setDraft((await response.json()) as Layout);
      setMessage("Saved. Screens pick it up within half a minute.");
      onSaved();
    } catch (error) {
      setMessage((error as Error).message);
    }
  };

  const remove = async () => {
    if (!draft.id || !confirm(`Delete the layout ${draft.name}?`)) return;
    await send("DELETE", `/layouts/${draft.id}`);
    onSaved();
  };

  const name = (t: Tile) => plugins.find((p) => p.id === t.plugin)?.name ?? t.plugin;

  return (
    <div className="mt-3 max-w-4xl space-y-3">
      <div className="flex flex-wrap items-end gap-3">
        <label>
          Layout name
          <input
            className="field"
            maxLength={60}
            value={draft.name}
            onChange={(e) => setDraft({ ...draft, name: e.target.value })}
          />
        </label>
        <label className="flex items-center gap-2 py-2">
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
        <label>
          Add a widget
          <select className="field" value="" onChange={(e) => add(e.target.value)}>
            <option value="">Choose…</option>
            {widgets.map((w) => (
              <option key={w.key} value={w.key}>
                {w.plugin.name}
              </option>
            ))}
          </select>
        </label>
      </div>
      <div className="flex flex-wrap gap-2" role="group" aria-label="Widgets on this page">
        {draft.tiles.map((t, index) => (
          <button key={index} className="button" aria-pressed={index === selected} onClick={() => setSelected(index)}>
            {name(t)}
          </button>
        ))}
      </div>
      <div
        className="relative aspect-video touch-none rounded-2xl bg-slate-900 select-none"
        onPointerMove={move}
        onPointerUp={() => setDrag(undefined)}
      >
        {draft.tiles.map((t, index) => (
          <div
            key={index}
            className={`absolute cursor-move rounded-xl border-2 p-2 ${index === selected ? "border-sky-400 bg-slate-700" : "border-slate-700 bg-slate-800"}`}
            style={{
              left: `${((t.column - 1) / COLUMNS) * 100}%`,
              top: `${((t.row - 1) / ROWS) * 100}%`,
              width: `${(t.width / COLUMNS) * 100}%`,
              height: `${(t.height / ROWS) * 100}%`,
            }}
            onPointerDown={(e) => start(e, index, false)}
          >
            {name(t)}
            <span
              aria-hidden="true"
              className="absolute right-0 bottom-0 h-5 w-5 cursor-nwse-resize rounded-tl-lg bg-slate-500"
              onPointerDown={(e) => start(e, index, true)}
            />
          </div>
        ))}
      </div>
      {tile && (
        <fieldset className="flex flex-wrap items-end gap-3">
          <legend className="text-slate-400">{name(tile)}</legend>
          {(["column", "row", "width", "height"] as const).map((field) => (
            <label key={field} className="w-24 capitalize">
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
          <label>
            Take turns with
            <select className="field" value="" onChange={(e) => add(e.target.value, tile)}>
              <option value="">Choose…</option>
              {widgets.map((w) => (
                <option key={w.key} value={w.key}>
                  {w.plugin.name}
                </option>
              ))}
            </select>
          </label>
          <WidgetOptions
            key={`${selected}/${tile.plugin}`}
            plugin={tile.plugin}
            values={tile.options ?? {}}
            onChange={(options) => change(selected, { ...tile, options })}
          />
          <button
            className="button"
            onClick={() => {
              setDraft({ ...draft, tiles: draft.tiles.filter((_, i) => i !== selected) });
              setSelected(0);
            }}
          >
            Remove widget
          </button>
        </fieldset>
      )}
      <div className="flex gap-3">
        <button className="button" onClick={() => void save()}>
          Save layout
        </button>
        {draft.id && (
          <button className="button" onClick={() => void remove()}>
            Delete layout
          </button>
        )}
      </div>
      {message && <p className="text-amber-400">{message}</p>}
    </div>
  );
}
