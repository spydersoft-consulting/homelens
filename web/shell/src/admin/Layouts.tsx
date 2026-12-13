import { useState } from "react";
import type { Layout } from "../layout/types";
import { usePlugins } from "../plugins/usePlugins";
import { useResource } from "../useResource";
import { LayoutEditor } from "./LayoutEditor";

export function Layouts({ onChanged }: { onChanged: () => void }) {
  const { data: layouts, reload } = useResource<Layout[]>("/layouts");
  const { plugins } = usePlugins();
  const [editing, setEditing] = useState<string>();

  const blank = { name: "New layout", tiles: [], isDefault: layouts?.length === 0 };
  const current = editing === "new" ? blank : layouts?.find((layout) => layout.id === editing);

  return (
    <section className="mt-8">
      <h2 className="text-2xl font-light">Layouts</h2>
      <div className="mt-3 flex flex-wrap gap-3">
        {layouts?.map((layout) => (
          <button key={layout.id} className="button" onClick={() => setEditing(layout.id)}>
            {layout.name}
            {layout.isDefault && " (default)"}
          </button>
        ))}
        <button className="button" onClick={() => setEditing("new")}>
          New layout
        </button>
      </div>
      {current && plugins && (
        <LayoutEditor
          key={editing}
          layout={current}
          plugins={plugins}
          onSaved={() => {
            // A new layout is found in the list once it reloads; a deleted one disappears from it.
            if (editing === "new") setEditing(undefined);
            reload();
            onChanged();
          }}
        />
      )}
    </section>
  );
}
