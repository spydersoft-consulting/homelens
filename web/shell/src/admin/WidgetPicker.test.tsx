import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { PluginInfo } from "../plugins/types";
import { WidgetPicker } from "./WidgetPicker";

const plugin = (id: string, name: string, ...widgets: string[]) =>
  ({ id, name, widgets: widgets.map((w) => ({ id: w.toLowerCase(), name: w })) }) as PluginInfo;

const clock = plugin("clock", "Clock", "Clock");
clock.widgets[0].description = "Time of day";

const plugins = [plugin("swing", "Swing Trade", "Trades", "Holdings", "Time"), clock];

const open = () => {
  const onPick = vi.fn();
  render(
    <>
      <WidgetPicker plugins={plugins} onPick={onPick}>
        Add widget
      </WidgetPicker>
      <button>outside</button>
    </>,
  );
  const trigger = screen.getByRole("button", { name: "Add widget" });
  fireEvent.click(trigger);
  return { onPick, trigger, search: screen.getByRole("searchbox", { name: "Search widgets" }) };
};

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("WidgetPicker", () => {
  it("narrows by plugin and widget, and picks the first match with Enter", () => {
    const { onPick, trigger, search } = open();
    expect(document.activeElement).toBe(search);

    fireEvent.change(search, { target: { value: "swing hold" } });
    expect(screen.queryByRole("button", { name: "Clock" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Swing Trade: Trades" })).toBeNull();
    fireEvent.keyDown(search, { key: "Enter" });

    expect(onPick).toHaveBeenCalledWith("swing/holdings");
    expect(screen.queryByRole("searchbox")).toBeNull();
    expect(document.activeElement).toBe(trigger);
  });

  it("shows descriptions, and searches them after names", () => {
    const { onPick, search } = open();
    expect(screen.getByRole("button", { name: "Clock", description: "Time of day" })).toBeDefined();

    fireEvent.change(search, { target: { value: "time" } });
    fireEvent.keyDown(search, { key: "Enter" });

    expect(onPick).toHaveBeenCalledWith("swing/time");
  });

  it("says when nothing matches", () => {
    const { onPick, search } = open();

    fireEvent.change(search, { target: { value: "nothing" } });
    fireEvent.keyDown(search, { key: "Enter" });

    expect(screen.getByText("No widgets match.")).toBeDefined();
    expect(onPick).not.toHaveBeenCalled();
  });

  it.each([
    ["Escape", (search: HTMLElement) => fireEvent.keyDown(search, { key: "Escape" })],
    ["a tap outside", () => fireEvent.pointerDown(screen.getByRole("button", { name: "outside" }))],
    ["focus leaving", () => screen.getByRole("button", { name: "outside" }).focus()],
  ])("closes on %s", async (_, leave) => {
    const { search } = open();

    leave(search);

    await vi.waitFor(() => expect(screen.queryByRole("searchbox")).toBeNull());
  });

  it("leaves the keyboard down on a touch screen", () => {
    vi.stubGlobal("matchMedia", () => ({ matches: true }));

    const { search } = open();

    expect(document.activeElement).not.toBe(search);
  });
});
