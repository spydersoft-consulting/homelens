import type { AnimationLevel } from "@spydersoft/homelens-sdk";
import { useEffect, useRef, useState, type CSSProperties } from "react";
import { loadWidget, type Widget } from "./loadWidget";
import type { PluginInfo, PluginState, WidgetInfo } from "./types";
import { useAutoScroll } from "./useAutoScroll";
import { useLongPress } from "./useLongPress";
import { usePluginBridge } from "./usePluginBridge";
import { WidgetBoundary } from "./WidgetBoundary";

interface Props {
  plugin: PluginInfo;
  widget: WidgetInfo;
  state: PluginState | undefined;
  animation: AnimationLevel;
  interactive: boolean;
  settings?: Record<string, unknown> | null;
  scale?: number;
  className?: string;
  style?: CSSProperties;
  /** Called when the widget is held down. */
  onLongPress?: () => void;
}

export function PluginWidget({
  plugin,
  widget,
  state,
  animation,
  interactive,
  settings,
  scale = 1,
  className = "",
  style,
  onLongPress,
}: Props) {
  const bridge = usePluginBridge(plugin.id);
  const [loaded, setLoaded] = useState<{ component?: Widget; failed?: boolean }>({});
  const [size, setSize] = useState({ width: 0, height: 0 });
  const container = useRef<HTMLElement>(null);
  // Where someone can scroll by hand, or nothing is to move, it stays still.
  useAutoScroll(container, !interactive && animation !== "none");
  const held = useLongPress(onLongPress);

  useEffect(() => {
    let cancelled = false;
    loadWidget(plugin, widget).then(
      (component) => !cancelled && setLoaded({ component }),
      (error: unknown) => {
        console.error(`Widget ${plugin.id}/${widget.id} did not load`, error);
        if (!cancelled) setLoaded({ failed: true });
      },
    );
    return () => {
      cancelled = true;
    };
    // The plugin list is fetched once, so these objects do not change under a placed widget.
  }, [plugin, widget]);

  useEffect(() => {
    // Offsets, unlike the bounding box, are not shrunk by a scaled preview.
    const { offsetWidth, offsetHeight } = container.current!;
    setSize({ width: offsetWidth, height: offsetHeight });
  }, [loaded.component]);

  const Component = loaded.component;
  return (
    <section
      ref={container}
      className={`min-h-0 overflow-auto [scrollbar-width:none] ${className}`}
      style={style}
      aria-label={plugin.name}
      {...held}
    >
      {loaded.failed && <p className="p-6 text-warn">{plugin.name} failed to load</p>}
      {Component && (
        /* A plugin's styles apply only below this. */
        <div data-plugin={plugin.id} className="h-full empty:hidden" style={scale === 1 ? undefined : { zoom: scale }}>
          <WidgetBoundary name={plugin.name}>
            <Component
              data={state?.data ?? undefined}
              stale={state?.stale ?? false}
              settings={settings ?? {}}
              size={size}
              animation={animation}
              interactive={interactive}
              {...bridge}
            />
          </WidgetBoundary>
        </div>
      )}
      {state?.error && !state.data && (
        <p className="p-6 text-muted">
          {plugin.name}: {state.error}
        </p>
      )}
      {state?.stale && state.data != null && <p className="px-6 text-sm text-warn">not up to date</p>}
    </section>
  );
}
