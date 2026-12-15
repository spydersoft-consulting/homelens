import type { AnimationLevel } from "@spydersoft/homelens-sdk";
import { useState, type CSSProperties } from "react";
import { PairingScreen } from "./auth/PairingScreen";
import type { Session } from "./auth/types";
import { displayProfiles } from "./kiosk/profiles";
import { current, spot, useNow, useTurns, within } from "./layout/pages";
import type { Layout, Screen, Tile } from "./layout/types";
import { Background } from "./screen/Background";
import { Notices } from "./screen/Notices";
import { useTheme } from "./screen/useTheme";
import { useScreenState } from "./screen/useScreenState";
import { PluginWidget } from "./plugins/PluginWidget";
import type { PluginInfo, WidgetInfo } from "./plugins/types";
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
    return <main className="min-h-screen p-10">{unreachable && <p className="text-warn">server unreachable</p>}</main>;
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
  widget: WidgetInfo;
  key: string;
  tile?: Tile;
}

/** The layout's widgets in reading order, or every loaded widget without a layout. */
function place(plugins: PluginInfo[], layout: Layout | null): Placed[] {
  const loaded = plugins.filter((plugin) => plugin.status === "loaded");
  if (!layout) {
    return loaded.flatMap((plugin) =>
      plugin.widgets.map((widget) => ({ plugin, widget, key: `${plugin.id}/${widget.id}` })),
    );
  }

  return [...layout.tiles]
    .sort((a, b) => a.row - b.row || a.column - b.column)
    .flatMap((tile) => {
      const plugin = loaded.find((candidate) => candidate.id === tile.plugin);
      const widget = plugin?.widgets.find((candidate) => candidate.id === tile.widget);
      return plugin && widget
        ? [{ plugin, widget, key: `${layout.id}/${tile.plugin}/${tile.widget}/${spot(tile)}`, tile }]
        : [];
    });
}

/** Where a tile sits, for the grid classes to pick up. */
const area = (tile: Tile) =>
  ({
    "--column": `${tile.column} / span ${tile.width}`,
    "--row": `${tile.row} / span ${tile.height}`,
  }) as CSSProperties;

function Widgets({ title, animation, interactive, fixed, onRefused }: WidgetsProps) {
  const { plugins, unreachable } = usePlugins();
  const states = usePluginStates(onRefused);
  const { data: info } = useResource<Screen>("/screen", REFRESH_MS);
  const now = useNow(5_000);
  useTheme(info?.theme);
  const [chosen, setChosen] = useState<string>();
  const asked = useScreenState();

  const pages = current(info?.pages ?? [], now);
  const pageTurn = useTurns(pages[0]?.pageSeconds ?? 30);
  // A person picks the page on a view that takes input; a kiosk takes them in turn. Either way, one asked for from
  // elsewhere comes first.
  const layout =
    asked.page ?? (fixed ? pages[pageTurn % (pages.length || 1)] : pages.find((p) => p.id === chosen)) ?? pages[0];
  const turn = useTurns(layout?.regionSeconds ?? 10);

  const placed = plugins && info ? place(plugins, layout ?? null) : [];
  const spots = new Map<string, string[]>();
  for (const { tile, key } of placed) {
    if (tile) spots.set(spot(tile), [...(spots.get(spot(tile)) ?? []), key]);
  }
  const shares = ({ tile }: Placed) => Boolean(tile && spots.get(spot(tile))!.length > 1);
  // Only a screen nobody touches fades: elsewhere the tiles may stack, where a tile kept unseen would take room.
  const fades = fixed && animation !== "none";
  const waiting = ({ tile, key }: Placed) => {
    const sharing = tile && spots.get(spot(tile));
    return Boolean(sharing && sharing[turn % sharing.length] !== key);
  };

  // A layout has no margins or gaps: widgets pad themselves.
  const grid = !layout
    ? "grid content-start gap-8 p-4 md:grid-cols-2 lg:p-10 xl:grid-cols-3"
    : fixed
      ? "grid h-full grid-cols-12 grid-rows-8"
      : "flex flex-col lg:grid lg:min-h-full lg:grid-cols-12 lg:grid-rows-8";
  const night = fixed && info?.night && within(info.night.from, info.night.to, now) ? info.night : null;

  const off = info?.backgroundOff;
  const background = off && within(off.from, off.to, now) ? null : info?.background;

  return (
    <main className={fixed ? "h-screen overflow-hidden" : "min-h-screen lg:h-screen"}>
      <h1 className="sr-only">{title}</h1>
      {unreachable && <p className="text-warn">server unreachable</p>}
      {!fixed && pages.length > 1 && (
        <nav className="flex flex-wrap gap-2 p-3" aria-label="Pages">
          {pages.map((page) => (
            <button
              key={page.id}
              className="button"
              aria-pressed={page.id === layout?.id}
              onClick={() => setChosen(page.id)}
            >
              {page.name}
            </button>
          ))}
        </nav>
      )}
      <div className={grid}>
        {/* Stays put while the widgets on it fade, so the page behind never shows. */}
        {fades &&
          placed
            .filter((item) => shares(item) && spots.get(spot(item.tile!))![0] === item.key)
            .map(({ tile, key }) => (
              <div
                key={`under ${key}`}
                className="bg-surface [grid-column:var(--column)] [grid-row:var(--row)]"
                style={area(tile!)}
              />
            ))}
        {placed.map((item) => (
          <PluginWidget
            key={item.key}
            plugin={item.plugin}
            widget={item.widget}
            state={states[item.plugin.id]}
            animation={animation}
            interactive={interactive}
            settings={item.tile?.options}
            scale={((info?.scale ?? 100) * (item.tile?.scale ?? 100)) / 10_000}
            className={[
              item.tile &&
                (fixed
                  ? "[grid-column:var(--column)] [grid-row:var(--row)]"
                  : "lg:[grid-column:var(--column)] lg:[grid-row:var(--row)]"),
              !(fades && shares(item)) && "bg-surface",
              fades && shares(item) && "transition-[opacity,visibility] duration-500",
              // The one leaving goes first, then the next one comes.
              waiting(item) ? (fades ? "invisible opacity-0" : "hidden") : fades && shares(item) && "delay-500",
            ]
              .filter(Boolean)
              .join(" ")}
            style={item.tile && area(item.tile)}
          />
        ))}
      </div>
      <Background name={background} animation={animation} />
      <Notices notices={asked.notices} interactive={interactive} />
      {asked.asleep && <div data-testid="asleep" className="fixed inset-0 z-30 bg-black" />}
      {night && (
        <div
          data-testid="night"
          className="pointer-events-none fixed inset-0 z-30 bg-black"
          style={{ opacity: 1 - night.brightness / 100 }}
        />
      )}
    </main>
  );
}
