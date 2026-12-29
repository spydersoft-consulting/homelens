import { expect, test } from "vitest";
import { widgetLabel, type PluginInfo } from "./types";

const plugin = (widgets: PluginInfo["widgets"]) => ({ name: "Swing Trade", widgets }) as PluginInfo;

test("a widget is named only when its plugin has several", () => {
  const two = plugin([{ id: "trades", name: "Trades" }, { id: "trade-chart" }]);

  expect(widgetLabel(plugin([{ id: "trades", name: "Trades" }]), "trades")).toBe("Swing Trade");
  expect(widgetLabel(two, "trades")).toBe("Swing Trade: Trades");
  expect(widgetLabel(two, "trade-chart")).toBe("Swing Trade: trade-chart");
});
