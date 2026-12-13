import type { AnimationLevel } from "@spydersoft/homelens-sdk";
import { useEffect, useRef, useState } from "react";
import { loadWidget, type Widget } from "./loadWidget";
import type { PluginInfo, PluginState } from "./types";
import { WidgetBoundary } from "./WidgetBoundary";

interface Props {
  plugin: PluginInfo;
  expose: string;
  state: PluginState | undefined;
  animation: AnimationLevel;
}

export function PluginWidget({ plugin, expose, state, animation }: Props) {
  const [loaded, setLoaded] = useState<{ component?: Widget; failed?: boolean }>({});
  const [size, setSize] = useState({ width: 0, height: 0 });
  const container = useRef<HTMLElement>(null);

  useEffect(() => {
    let cancelled = false;
    loadWidget(plugin.id, plugin.entry!, expose).then(
      (component) => !cancelled && setLoaded({ component }),
      (error: unknown) => {
        console.error(`Widget ${plugin.id}/${expose} did not load`, error);
        if (!cancelled) setLoaded({ failed: true });
      },
    );
    return () => {
      cancelled = true;
    };
  }, [plugin.id, plugin.entry, expose]);

  useEffect(() => {
    const box = container.current!.getBoundingClientRect();
    setSize({ width: box.width, height: box.height });
  }, [loaded.component]);

  const Component = loaded.component;
  return (
    <section ref={container} className="rounded-3xl bg-slate-900 p-8" aria-label={plugin.name}>
      {loaded.failed && <p className="text-amber-400">{plugin.name} failed to load</p>}
      {Component && (
        <WidgetBoundary name={plugin.name}>
          <Component
            data={state?.data ?? undefined}
            stale={state?.stale ?? false}
            settings={{}}
            size={size}
            animation={animation}
          />
        </WidgetBoundary>
      )}
      {state?.error && !state.data && (
        <p className="text-slate-400">
          {plugin.name}: {state.error}
        </p>
      )}
      {state?.stale && state.data != null && <p className="text-sm text-amber-400">not up to date</p>}
    </section>
  );
}
