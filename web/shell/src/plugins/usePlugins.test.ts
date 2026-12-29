import { renderHook } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import type { PluginInfo } from "./types";
import { useReloadOnChange } from "./usePlugins";

afterEach(() => vi.unstubAllGlobals());

const installed = (version: string) => [{ id: "swing-trade", version, widgets: [] }] as unknown as PluginInfo[];

test("the page reloads once a plugin changes", () => {
  const reload = vi.fn();
  vi.stubGlobal("location", { reload });
  const { rerender } = renderHook(({ plugins }) => useReloadOnChange(plugins), {
    initialProps: { plugins: installed("1.0.0") },
  });

  rerender({ plugins: installed("1.0.0") });
  expect(reload).not.toHaveBeenCalled();

  rerender({ plugins: installed("1.1.0") });
  expect(reload).toHaveBeenCalledOnce();
});
