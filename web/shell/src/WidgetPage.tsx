import type { AnimationLevel } from "@spydersoft/homelens-sdk";
import type { CSSProperties } from "react";
import { PairingScreen } from "./auth/PairingScreen";
import type { Session } from "./auth/types";
import { displayProfiles } from "./kiosk/profiles";
import type { Layout, Tile } from "./layout/types";
import { PluginWidget } from "./plugins/PluginWidget";
import type { PluginInfo } from "./plugins/types";
import { usePlugins } from "./plugins/usePlugins";
import { usePluginStates } from "./plugins/usePluginStates";
import { useResource } from "./useResource";

// How soon a change made on the administration page reaches a screen.
const REFRESH_MS = 30_000;

interface Props {
  title: string;
  animation: AnimationLevel;
  /** A view that takes input, for whoever may give it. A kiosk never does. */
  interactive?: boolean;
}

/** The kiosk and display pages: the widgets for a paired screen or an administrator, else the pairing code. */
export function WidgetPage(props: Props) {
  const { data: session, unreachable, reload } = useResource<Session>("/session", REFRESH_MS);

  if (!session) {
    return (
      <main className="min-h-screen p-10">{unreachable && <p className="text-amber-400">server unreachable</p>}</main>
    );
  }
  if (!session.admin && !session.device) return <PairingScreen onPaired={reload} />;

  const assigned = session.device?.profile;
  const animation =
    assigned && Object.hasOwn(displayProfiles, assigned) ? displayProfiles[assigned].animation : props.animation;
  const interactive = Boolean(props.interactive) && (session.admin || Boolean(session.device?.canInteract));
  return (
    <Widgets
      title={props.title}
      animation={animation}
      interactive={interactive}
      fixed={!props.interactive}
      onRefused={reload}
    />
  );
}

interface WidgetsProps {
  title: string;
  animation: AnimationLevel;
  interactive: boolean;
  /** Fills the screen exactly, rather than scrolling on a small one. */
  fixed: boolean;
  onRefused: () => void;
}

interface Placed {
  plugin: PluginInfo;
  expose: string;
  key: string;
  tile?: Tile;
}

/** The layout's widgets in reading order, or every loaded widget without a layout. */
function place(plugins: PluginInfo[], layout: Layout | null): Placed[] {
  const loaded = plugins.filter((plugin) => plugin.status === "loaded");
  if (!layout) {
    return loaded.flatMap((plugin) =>
      plugin.widgets.map((widget) => ({ plugin, expose: widget.expose, key: `${plugin.id}/${widget.id}` })),
    );
  }

  return [...layout.tiles]
    .sort((a, b) => a.row - b.row || a.column - b.column)
    .flatMap((tile) => {
      const plugin = loaded.find((candidate) => candidate.id === tile.plugin);
      const widget = plugin?.widgets.find((candidate) => candidate.id === tile.widget);
      return plugin && widget
        ? [{ plugin, expose: widget.expose, key: `${tile.plugin}/${tile.widget}/${tile.column},${tile.row}`, tile }]
        : [];
    });
}

function Widgets({ title, animation, interactive, fixed, onRefused }: WidgetsProps) {
  const { plugins, unreachable } = usePlugins();
  const states = usePluginStates(onRefused);
  const { data: layout } = useResource<Layout | null>("/layout", REFRESH_MS);
  const ready = plugins && layout !== undefined;

  const grid = !layout
    ? "grid content-start gap-8 md:grid-cols-2 xl:grid-cols-3"
    : fixed
      ? "grid h-full grid-cols-12 grid-rows-8 gap-6"
      : "flex flex-col gap-6 lg:grid lg:min-h-full lg:grid-cols-12 lg:grid-rows-8";

  return (
    <main className={fixed ? "h-screen overflow-hidden p-10" : "min-h-screen p-4 lg:h-screen lg:p-10"}>
      <h1 className="sr-only">{title}</h1>
      {unreachable && <p className="text-amber-400">server unreachable</p>}
      <div className={grid}>
        {ready &&
          place(plugins, layout).map(({ plugin, expose, key, tile }) => (
            <PluginWidget
              key={key}
              plugin={plugin}
              expose={expose}
              state={states[plugin.id]}
              animation={animation}
              interactive={interactive}
              settings={tile?.options}
              className={
                tile
                  ? fixed
                    ? "[grid-column:var(--column)] [grid-row:var(--row)]"
                    : "lg:[grid-column:var(--column)] lg:[grid-row:var(--row)]"
                  : ""
              }
              style={
                tile &&
                ({
                  "--column": `${tile.column} / span ${tile.width}`,
                  "--row": `${tile.row} / span ${tile.height}`,
                } as CSSProperties)
              }
            />
          ))}
      </div>
    </main>
  );
}
