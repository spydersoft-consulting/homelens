import { loadRemote } from "@module-federation/runtime";
import { act, cleanup, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { App } from "./App";

vi.mock("@module-federation/runtime", () => ({ loadRemote: vi.fn(), registerRemotes: vi.fn() }));

const plugin = (id: string, status: string, error: string | null = null) => ({
  id,
  name: id,
  version: "0.1.0",
  status,
  error,
  entry: status === "loaded" ? `/plugins/${id}/web/mf-manifest.json` : null,
  widgets: status === "loaded" ? [{ id, expose: "widget" }] : [],
  refreshSeconds: 3600,
});

class FakeEventSource extends EventTarget {
  static CLOSED = 2;
  static last: FakeEventSource;
  readyState = 1;
  onerror: (() => void) | null = null;

  constructor() {
    super();
    FakeEventSource.last = this;
  }

  close() {
    this.readyState = FakeEventSource.CLOSED;
  }

  push(state: object) {
    act(() => {
      this.dispatchEvent(new MessageEvent("plugin", { data: JSON.stringify(state) }));
    });
  }
}

const serve = (...plugins: ReturnType<typeof plugin>[]) => {
  vi.stubGlobal("EventSource", FakeEventSource);
  vi.stubGlobal("fetch", async () => Response.json(plugins));
};

const greeting = (id: string) => ({ id, data: { greeting: "from the server" }, stale: false, error: null });

const Greeting = ({ data }: { data?: { greeting: string } }) => <p>widget {data?.greeting}</p>;

const renderAt = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  );

describe("App", () => {
  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it.each(["/", "/kiosk"])("shows loaded widgets with pushed data on %s", async (path) => {
    serve(plugin("good", "loaded"), plugin("bad", "failed", "assembly file not found"));
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });

    renderAt(path);
    await screen.findByText("widget");
    FakeEventSource.last.push(greeting("good"));

    expect(await screen.findByText("widget from the server")).toBeDefined();
    expect(screen.queryByText("assembly file not found")).toBeNull();
  });

  it.each([
    ["/kiosk", "reduced"],
    ["/kiosk/1080p60", "full"],
    ["/kiosk/4k30", "reduced"],
    ["/kiosk/4k60", "reduced"],
  ])("gives widgets the animation level of %s", async (path, level) => {
    serve(plugin("good", "loaded"));
    vi.mocked(loadRemote).mockResolvedValue({
      default: ({ animation }: { animation: string }) => <p>animation {animation}</p>,
    });

    renderAt(path);

    expect(await screen.findByText(`animation ${level}`)).toBeDefined();
  });

  it.each(["/kiosk/8k", "/kiosk/toString"])("refuses the unknown profile in %s", (path) => {
    serve();

    renderAt(path);

    expect(screen.getByText(/Unknown display profile/)).toBeDefined();
  });

  it("keeps the data and says so when the connection drops", async () => {
    serve(plugin("good", "loaded"));
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });

    renderAt("/kiosk");
    await screen.findByText("widget");
    FakeEventSource.last.push(greeting("good"));
    act(() => FakeEventSource.last.onerror!());

    expect(screen.getByText("widget from the server")).toBeDefined();
    expect(screen.getByText("not up to date")).toBeDefined();
  });

  it("says why a plugin has no data", async () => {
    serve(plugin("weather", "loaded"));
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });

    renderAt("/kiosk");
    await screen.findByText("widget");
    FakeEventSource.last.push({ id: "weather", data: null, stale: true, error: "set a latitude and longitude" });

    expect(screen.getByText("weather: set a latitude and longitude")).toBeDefined();
  });

  it("contains a widget that throws", async () => {
    serve(plugin("boom", "loaded"));
    vi.spyOn(console, "error").mockImplementation(() => undefined);
    vi.mocked(loadRemote).mockResolvedValue({
      default: () => {
        throw new Error("boom");
      },
    });

    renderAt("/kiosk");

    expect(await screen.findByText("boom failed")).toBeDefined();
  });

  it("says when a remote does not load", async () => {
    serve(plugin("gone", "loaded"));
    vi.spyOn(console, "error").mockImplementation(() => undefined);
    vi.mocked(loadRemote).mockRejectedValue(new Error("no manifest"));

    renderAt("/kiosk");

    expect(await screen.findByText("gone failed to load")).toBeDefined();
  });

  it("reports load errors on the administration page", async () => {
    serve(plugin("bad", "failed", "assembly file not found"));

    renderAt("/admin");

    expect(await screen.findByText("assembly file not found")).toBeDefined();
  });

  it("says when the server is unreachable", async () => {
    vi.stubGlobal("EventSource", FakeEventSource);
    vi.stubGlobal("fetch", async () => Promise.reject(new Error("offline")));

    renderAt("/kiosk");

    expect(await screen.findByText("server unreachable")).toBeDefined();
  });
});
