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
  // Opens on the default page rather than on nothing.
  const fallback = layouts?.find((layout) => layout.isDefault) ?? layouts?.[0];
  const current = editing === "new" ? blank : editing ? layouts?.find((layout) => layout.id === editing) : fallback;
  const key = editing === "new" ? "new" : current && "id" in current ? current.id : undefined;

  return (
    <section>
      <h2 className="text-2xl font-light">Layouts</h2>
      <div className="mt-3 flex flex-wrap gap-2">
        {layouts?.map((layout) => (
          <button
            key={layout.id}
            className="button aria-pressed:ring-2 aria-pressed:ring-accent"
            aria-pressed={layout.id === key}
            onClick={() => setEditing(layout.id)}
          >
            {layout.name}
            {layout.isDefault && " (default)"}
          </button>
        ))}
        <button
          className="button aria-pressed:ring-2 aria-pressed:ring-accent"
          aria-pressed={key === "new"}
          onClick={() => setEditing("new")}
        >
          New layout
        </button>
      </div>
      {current && plugins && (
        <LayoutEditor
          key={key}
          layout={current}
          plugins={plugins}
          onSaved={(id) => {
            // A new layout is found in the list once it reloads; a deleted one disappears from it.
            setEditing(id);
            reload();
            onChanged();
          }}
        />
      )}
    </section>
  );
}
