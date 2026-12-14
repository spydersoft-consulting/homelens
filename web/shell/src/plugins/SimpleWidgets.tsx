import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Dot, Item, List, Note, Panel, Stat, type Tone } from "@spydersoft/homelens-sdk/ui";

/* Widgets the shell draws itself, for plugins that ship no web part. */

interface ListData {
  title?: string | null;
  empty?: string | null;
  items?: { title: string; detail?: string | null; value?: string | null; tone?: Tone | null }[];
}

interface StatData {
  title?: string | null;
  stats?: { value: string; label?: string | null; detail?: string | null }[];
}

const Heading = ({ children }: { children?: string | null }) =>
  children ? <h2 className="mb-3 text-2xl text-muted">{children}</h2> : null;

export function ListWidget({ data }: WidgetProps) {
  const list = data as ListData | undefined;
  if (!list) return null;

  return (
    <Panel>
      <Heading>{list.title}</Heading>
      {list.items?.length ? (
        <List>
          {list.items.map((item, index) => (
            <Item
              key={index}
              lead={item.tone && <Dot tone={item.tone} className="mt-2" />}
              title={item.title}
              detail={item.detail}
              end={item.value}
            />
          ))}
        </List>
      ) : (
        <Note>{list.empty ?? "nothing to show"}</Note>
      )}
    </Panel>
  );
}

export function StatWidget({ data }: WidgetProps) {
  const figures = data as StatData | undefined;
  if (!figures) return null;

  return (
    <Panel>
      <Heading>{figures.title}</Heading>
      <div className="flex flex-wrap gap-x-12 gap-y-4">
        {figures.stats?.map((stat, index) => (
          <Stat key={index} label={stat.label} value={stat.value} detail={stat.detail} />
        ))}
      </div>
    </Panel>
  );
}
