import type { AnimationLevel } from "@spydersoft/homelens-sdk";
import { useEffect, useState, type CSSProperties } from "react";
import { send } from "./api";
import { PairingScreen } from "./auth/PairingScreen";
import type { Session } from "./auth/types";
import { displayProfiles } from "./kiosk/profiles";
import { current, spot, useNow, useTurns, within } from "./layout/pages";
import type { Layout, Screen, Tile } from "./layout/types";
import { Background } from "./screen/Background";
import { Notices } from "./screen/Notices";
import { useSwipe } from "./screen/useSwipe";
import { useTheme } from "./screen/useTheme";
import { useScreenState } from "./screen/useScreenState";
import { PluginWidget } from "./plugins/PluginWidget";
import type { PluginInfo, WidgetInfo } from "./plugins/types";
import { usePlugins } from "./plugins/usePlugins";
import { usePluginStates } from "./plugins/usePluginStates";
import { useResource } from "./useResource";

// How soon a change made on the administration page reaches a screen.
const REFRESH_MS = 30_000;
// How long a tablet is left alone before it goes back to the page it is scheduled to show.
const IDLE_SECONDS = 120;

interface Props {
  title: string;
  animation: AnimationLevel;
  /** A view that takes input, for whoever may give it. A kiosk never does. */
  interactive?: boolean;
  /** A touch screen of its own: widgets and pages change when asked to, not on a timer. */
  tablet?: boolean;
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
      fixed={!props.interactive || Boolean(props.tablet)}
      tablet={Boolean(props.tablet)}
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
  tablet: boolean;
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
    .flatMap((tile, index) => {
      const plugin = loaded.find((candidate) => candidate.id === tile.plugin);
      const widget = plugin?.widgets.find((candidate) => candidate.id === tile.widget);
      return plugin && widget
        ? [{ plugin, widget, key: `${layout.id}/${tile.plugin}/${tile.widget}/${spot(tile)}/${index}`, tile }]
        : [];
    });
}

/** Where a tile sits, for the grid classes to pick up. */
const area = (tile: Tile) =>
  ({
    "--column": `${tile.column} / span ${tile.width}`,
    "--row": `${tile.row} / span ${tile.height}`,
  }) as CSSProperties;

function Widgets({ title, animation, interactive, fixed, tablet, onRefused }: WidgetsProps) {
  const { plugins, unreachable } = usePlugins();
  const states = usePluginStates(onRefused);
  const { data: info } = useResource<Screen>("/screen", REFRESH_MS);
  const now = useNow(5_000);
  useTheme(info?.theme);
  const [chosen, setChosen] = useState<string>();
  const [picked, setPicked] = useState<Record<string, number>>({});
  const [focused, setFocused] = useState<string>();
  const asked = useScreenState();

  const pages = current(info?.pages ?? [], now);
  const pageTurn = useTurns(pages[0]?.pageSeconds ?? 30);
  // A person picks the page on a view that takes input; a kiosk takes them in turn. Either way, one asked for from
  // elsewhere comes first.
  const layout =
    asked.page ??
    (fixed && !tablet ? pages[pageTurn % (pages.length || 1)] : pages.find((p) => p.id === chosen)) ??
    pages[0];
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
    if (!sharing) return false;
    const shown = tablet ? (picked[spot(tile)] ?? 0) : turn;
    return sharing[shown % sharing.length] !== key;
  };

  const selectPage = (id: string) => {
    setChosen(id);
    setPicked({});
    setFocused(undefined);
  };
  const swipe = useSwipe(
    tablet && pages.length > 1 && !focused
      ? (direction) => {
          const at = Math.max(
            pages.findIndex((page) => page.id === layout?.id),
            0,
          );
          selectPage(pages[(at - direction + pages.length) % pages.length].id);
        }
      : undefined,
  );
  const idleSeconds = info?.idleSeconds ?? IDLE_SECONDS;
  useEffect(() => {
    const seconds = idleSeconds;
    if (!tablet || seconds <= 0) return;
    let timer: ReturnType<typeof setTimeout>;
    const rest = () => {
      clearTimeout(timer);
      timer = setTimeout(() => {
        setChosen(undefined);
        setPicked((previous) => (Object.keys(previous).length ? {} : previous));
        setFocused(undefined);
      }, seconds * 1000);
    };
    rest();
    window.addEventListener("pointerdown", rest);
    window.addEventListener("keydown", rest);
    return () => {
      clearTimeout(timer);
      window.removeEventListener("pointerdown", rest);
      window.removeEventListener("keydown", rest);
    };
  }, [tablet, idleSeconds]);
  const holding = placed.find((item) => item.key === focused);
  useEffect(() => {
    if (!focused) return;
    const close = (event: KeyboardEvent) => event.key === "Escape" && setFocused(undefined);
    window.addEventListener("keydown", close);
    return () => window.removeEventListener("keydown", close);
  }, [focused]);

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
    <main
      className={[
        fixed ? "h-screen overflow-hidden" : "min-h-screen lg:h-screen",
        tablet && "touch-manipulation select-none",
      ]
        .filter(Boolean)
        .join(" ")}
      onContextMenu={tablet ? (event) => event.preventDefault() : undefined}
      {...swipe}
    >
      <h1 className="sr-only">{title}</h1>
      {unreachable && <p className="text-warn">server unreachable</p>}
      {!fixed && pages.length > 1 && (
        <nav className="flex flex-wrap gap-2 p-3" aria-label="Pages">
          {pages.map((page) => (
            <button
              key={page.id}
              className="button"
              aria-pressed={page.id === layout?.id}
              onClick={() => selectPage(page.id)}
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
            onLongPress={tablet ? () => setFocused(item.key) : undefined}
          />
        ))}
        {tablet &&
          [...spots]
            .filter(([, keys]) => keys.length > 1)
            .map(([where, keys]) => {
              const first = placed.find((item) => item.key === keys[0])!;
              const shown = (picked[where] ?? 0) % keys.length;
              return (
                <div
                  key={`switch ${where}`}
                  className="pointer-events-none z-[15] flex items-end justify-center pb-1 [grid-column:var(--column)] [grid-row:var(--row)]"
                  style={area(first.tile!)}
                >
                  <div
                    role="group"
                    aria-label="Widgets here"
                    className="pointer-events-auto flex rounded-full bg-canvas/70 px-1"
                  >
                    {keys.map((key, index) => (
                      <button
                        key={key}
                        aria-label={`Show ${placed.find((item) => item.key === key)!.plugin.name}`}
                        aria-pressed={index === shown}
                        className="grid h-10 w-10 place-items-center"
                        onClick={() => setPicked((previous) => ({ ...previous, [where]: index }))}
                      >
                        <span className={`h-3 w-3 rounded-full ${index === shown ? "bg-accent" : "bg-muted"}`} />
                      </button>
                    ))}
                  </div>
                </div>
              );
            })}
      </div>
      {tablet && pages.length > 1 && (
        <nav
          aria-label="Pages"
          className="fixed bottom-1 left-1/2 z-[15] flex -translate-x-1/2 rounded-full bg-canvas/70 px-1"
        >
          {pages.map((page) => (
            <button
              key={page.id}
              aria-label={`Show ${page.name}`}
              aria-pressed={page.id === layout?.id}
              className="grid h-10 w-10 place-items-center"
              onClick={() => selectPage(page.id)}
            >
              <span className={`h-3 w-3 rounded-full ${page.id === layout?.id ? "bg-accent" : "bg-muted"}`} />
            </button>
          ))}
        </nav>
      )}
      {holding && (
        <div role="dialog" aria-label={`${holding.plugin.name} full screen`} className="fixed inset-0 z-20 bg-surface">
          <PluginWidget
            plugin={holding.plugin}
            widget={holding.widget}
            state={states[holding.plugin.id]}
            animation={animation}
            interactive={interactive}
            settings={holding.tile?.options}
            scale={((info?.scale ?? 100) * (holding.tile?.scale ?? 100)) / 10_000}
            className="h-full pr-20"
          />
          <button
            className="button absolute right-4 top-4 h-12 w-12"
            aria-label="Close"
            onClick={() => setFocused(undefined)}
          >
            ✕
          </button>
        </div>
      )}
      <Background name={background} animation={animation} />
      <Notices notices={asked.notices} interactive={interactive} />
      {asked.asleep && (
        <div
          data-testid="asleep"
          className="fixed inset-0 z-30 bg-black"
          onClick={tablet && interactive ? () => void send("POST", "/screen/wake").catch(() => undefined) : undefined}
        />
      )}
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
