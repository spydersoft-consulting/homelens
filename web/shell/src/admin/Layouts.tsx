import { Link, useNavigate, useParams } from "react-router-dom";
import { COLUMNS, ROWS, type Layout } from "../layout/types";
import { usePlugins } from "../plugins/usePlugins";
import { useResource } from "../useResource";
import { LayoutEditor } from "./LayoutEditor";

/** A small picture of where a page's widgets are. */
function Thumbnail({ layout }: { layout: Layout }) {
  return (
    <span
      aria-hidden
      className="grid aspect-video w-28 shrink-0 gap-px rounded-md bg-canvas p-1 ring-1 ring-raised"
      style={{
        gridTemplateColumns: `repeat(${COLUMNS}, 1fr)`,
        gridTemplateRows: `repeat(${ROWS}, 1fr)`,
      }}
    >
      {layout.tiles.map((tile, index) => (
        <span
          key={index}
          className="rounded-xs bg-muted/50"
          style={{
            gridColumn: `${tile.column} / span ${tile.width}`,
            gridRow: `${tile.row} / span ${tile.height}`,
          }}
        />
      ))}
    </span>
  );
}

export function Layouts() {
  const { data: layouts } = useResource<Layout[]>("/layouts");

  return (
    <section className="max-w-4xl">
      <div className="flex items-center justify-between gap-3">
        <h2 className="page-title">Layouts</h2>
        <Link className="button button-primary" to="layouts/new">
          New layout
        </Link>
      </div>
      <ul className="card mt-4 divide-y divide-raised p-0">
        {layouts?.map((layout) => (
          <li key={layout.id}>
            <Link
              className="disclosure justify-start gap-4"
              to={`layouts/${layout.id}`}
              aria-label={layout.isDefault ? `${layout.name} (default)` : layout.name}
            >
              <Thumbnail layout={layout} />
              <span>
                <strong className="block">{layout.name}</strong>
                <span className="text-sm text-muted">
                  {layout.tiles.length === 1 ? "1 widget" : `${layout.tiles.length} widgets`}
                  {layout.isDefault && " · default"}
                  {layout.from && layout.to && ` · ${layout.from} to ${layout.to}`}
                </span>
              </span>
              <span aria-hidden className="ml-auto text-muted">
                ▸
              </span>
            </Link>
          </li>
        ))}
        {layouts?.length === 0 && <li className="p-4 text-muted">No layouts yet.</li>}
      </ul>
    </section>
  );
}

export function LayoutPage({ onChanged }: { onChanged: () => void }) {
  const { id } = useParams();
  const navigate = useNavigate();
  const { data: layouts, reload } = useResource<Layout[]>("/layouts");
  const { plugins } = usePlugins();
  const current =
    id === "new"
      ? layouts && { name: "New layout", tiles: [], isDefault: layouts.length === 0 }
      : layouts?.find((layout) => layout.id === id);

  return (
    <section>
      <Link className="text-sm text-muted hover:text-ink" to="/admin">
        ← Layouts
      </Link>
      <h2 className="page-title mt-2">{current?.name ?? "Layout"}</h2>
      {current && plugins && (
        <LayoutEditor
          key={id}
          layout={current}
          plugins={plugins}
          onSaved={(saved) => {
            onChanged();
            // A deleted layout leaves nothing to edit.
            if (!saved) return void navigate("/admin");
            reload();
            if (saved !== id) void navigate(`/admin/layouts/${saved}`, { replace: true });
          }}
        />
      )}
    </section>
  );
}
