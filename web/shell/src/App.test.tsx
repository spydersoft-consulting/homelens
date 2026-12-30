import { loadRemote } from "@module-federation/runtime";
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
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
  static screen: FakeEventSource;
  readyState = 1;
  onerror: (() => void) | null = null;

  constructor(url = "") {
    super();
    if (url.endsWith("/screen/events")) FakeEventSource.screen = this;
    else FakeEventSource.last = this;
  }

  state(state: object) {
    act(() => {
      this.dispatchEvent(new MessageEvent("state", { data: JSON.stringify(state) }));
    });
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

const paired = {
  id: "1",
  name: "TV",
  profile: null as string | null,
  createdAt: "",
  lastSeenAt: "2026-01-01T00:00:00",
  pages: [] as string[],
  nightFrom: null,
  nightTo: null,
  nightBrightness: 0,
  theme: null as string | null,
  canInteract: false,
};
const signedIn = { admin: true, device: null as typeof paired | null, signIn: { oidc: true, password: true } };

/** Answers each API path from a table; anything else is the plugin list. */
const serve = (...plugins: ReturnType<typeof plugin>[]) => serveWith({}, ...plugins);

const serveWith = (responses: Record<string, () => Response>, ...plugins: ReturnType<typeof plugin>[]) => {
  vi.stubGlobal("EventSource", FakeEventSource);
  const fetch = vi.fn(async (url: string, init?: RequestInit) => {
    const key = `${init?.method ?? "GET"} ${url.replace("/api/v1", "")}`;
    if (responses[key]) return responses[key]();
    if (key === "GET /session") return Response.json(signedIn);
    if (key === "GET /devices") return Response.json([]);
    if (key === "GET /layouts") return Response.json([]);
    if (key === "GET /plugins/packages") return Response.json({ uploadAllowed: true, packages: [] });
    if (key === "GET /event-key") return Response.json({ set: false });
    if (key === "GET /connections") return Response.json({ types: [], connections: [] });
    if (key === "GET /home-assistant/entities") return Response.json({ entities: [], error: null });
    if (key.endsWith("/settings/widget")) return Response.json([]);
    if (key === "GET /screen") return Response.json({ id: null, pages: [], night: null });
    return Response.json(plugins);
  });
  vi.stubGlobal("fetch", fetch);
  return fetch;
};

const session = (value: object) => () => Response.json({ ...signedIn, ...value });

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
    FakeEventSource.last = undefined as unknown as FakeEventSource;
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

    renderAt("/admin/plugins");

    expect(await screen.findByText("assembly file not found")).toBeDefined();
  });

  it("shows a code on an unpaired screen", async () => {
    serveWith({
      "GET /session": session({ admin: false }),
      "POST /pairing": () => Response.json({ code: "ABC234", pollToken: "poll" }),
    });

    renderAt("/kiosk");

    expect(await screen.findByText("ABC234")).toBeDefined();
  });

  it("offers a code to scan on an unpaired screen", async () => {
    serveWith({
      "GET /session": session({ admin: false }),
      "POST /pairing": () => Response.json({ code: "ABC234", pollToken: "poll" }),
    });

    renderAt("/kiosk");

    const image = (await screen.findByAltText("Scan to approve this screen")) as HTMLImageElement;
    await vi.waitFor(() => expect(image.src).toContain("data:image/svg+xml"));
  });

  it("gives a paired screen its assigned profile", async () => {
    serveWith(
      { "GET /session": session({ admin: false, device: { ...paired, profile: "1080p60" } }) },
      plugin("good", "loaded"),
    );
    vi.mocked(loadRemote).mockResolvedValue({
      default: ({ animation }: { animation: string }) => <p>animation {animation}</p>,
    });

    renderAt("/kiosk");

    expect(await screen.findByText("animation full")).toBeDefined();
  });

  it("returns to the pairing code when the screen is revoked", async () => {
    let revoked = false;
    serveWith({
      "GET /session": () => Response.json({ ...signedIn, admin: false, device: revoked ? null : paired }),
      "POST /pairing": () => Response.json({ code: "ABC234", pollToken: "poll" }),
    });
    renderAt("/kiosk");
    await vi.waitFor(() => expect(FakeEventSource.last).toBeDefined());

    revoked = true;
    act(() => {
      FakeEventSource.last.readyState = FakeEventSource.CLOSED;
      FakeEventSource.last.onerror!();
    });

    expect(await screen.findByText("ABC234")).toBeDefined();
  });

  it("asks an anonymous visitor to sign in to administer", async () => {
    serveWith({ "GET /session": session({ admin: false }) });

    renderAt("/admin");

    expect(await screen.findByRole("link", { name: "Sign in" })).toBeDefined();
    expect(screen.queryByText("Screens")).toBeNull();
  });

  it("fills in the code from a scanned address", async () => {
    serveWith({});
    renderAt("/admin/screens?code=ABC234");

    expect(((await screen.findByLabelText("Code")) as HTMLInputElement).value).toBe("ABC234");
  });

  it("pairs the screen it is on", async () => {
    const fetch = serveWith({
      "POST /pairing": () => Response.json({ code: "XYZ789", pollToken: "poll" }),
      "POST /devices/approve": () => new Response(null, { status: 204 }),
      "POST /pairing/claim": () => Response.json({}),
    });
    renderAt("/admin/screens");

    fireEvent.change(await screen.findByLabelText("Name"), { target: { value: "Kitchen tablet" } });
    fireEvent.click(await screen.findByRole("button", { name: "Pair this screen" }));

    await vi.waitFor(() =>
      expect(fetch).toHaveBeenCalledWith(
        "/api/v1/pairing/claim",
        expect.objectContaining({ body: JSON.stringify({ pollToken: "poll" }) }),
      ),
    );
    expect(fetch).toHaveBeenCalledWith(
      "/api/v1/devices/approve",
      expect.objectContaining({ body: JSON.stringify({ code: "XYZ789", name: "Kitchen tablet", profile: null }) }),
    );
  });

  it("sends the code an administrator enters", async () => {
    const fetch = serveWith({ "POST /devices/approve": () => new Response(null, { status: 204 }) });
    renderAt("/admin/screens");

    fireEvent.change(await screen.findByLabelText("Code"), { target: { value: "abc234" } });
    fireEvent.change(screen.getByLabelText("Name"), { target: { value: "Office TV" } });
    fireEvent.click(screen.getByRole("button", { name: "Pair" }));

    await vi.waitFor(() =>
      expect(fetch).toHaveBeenCalledWith(
        "/api/v1/devices/approve",
        expect.objectContaining({ body: JSON.stringify({ code: "abc234", name: "Office TV", profile: null }) }),
      ),
    );
  });

  it("changes the display of a paired screen", async () => {
    const device = { id: "d", name: "Hall", profile: "4k30", pages: [], lastSeenAt: "2026-01-01T00:00:00Z" };
    const fetch = serveWith({
      "GET /devices": () => Response.json([device]),
      "PUT /devices/d": () => new Response(null, { status: 204 }),
    });
    renderAt("/admin/screens/d");

    fireEvent.change(await screen.findByLabelText("Display"), { target: { value: "" } });

    await waitFor(() =>
      expect(fetch).toHaveBeenCalledWith(
        "/api/v1/devices/d",
        expect.objectContaining({ method: "PUT", body: expect.stringContaining('"profile":null') }),
      ),
    );
  });

  it("adds entities by ticking them in Home Assistant", async () => {
    const list = {
      name: "entities",
      kind: "list",
      label: "Entities",
      help: null,
      secret: false,
      choices: null,
      items: [
        { name: "entity", kind: "entity", label: "Entity", help: null, secret: false, choices: null, items: null },
      ],
    };
    const fetch = serveWith(
      {
        "GET /plugins/good/settings/schema": () => Response.json([list]),
        "GET /plugins/good/settings": () => Response.json({ entities: [] }),
        "PUT /plugins/good/settings": () => new Response(null, { status: 204 }),
        "GET /home-assistant/entities": () =>
          Response.json({
            entities: [
              { id: "light.hall", name: "Hall", room: "Hallway" },
              { id: "switch.kettle", name: "Kettle", room: "Kitchen" },
              { id: "sensor.kettle_signal", name: "Kettle signal", room: "Kitchen", minor: true },
            ],
            error: null,
          }),
      },
      plugin("good", "loaded"),
    );
    renderAt("/admin/plugins");

    fireEvent.click(await screen.findByRole("button", { name: "good settings" }));
    fireEvent.click(await screen.findByRole("button", { name: "Browse Home Assistant" }));
    fireEvent.change(await screen.findByLabelText("Search entities"), { target: { value: "kett" } });
    expect(screen.queryByRole("checkbox", { name: /Hall/ })).toBeNull();
    expect(screen.queryByRole("checkbox", { name: /signal/ })).toBeNull();
    fireEvent.change(screen.getByLabelText("Room"), { target: { value: "Kitchen" } });
    fireEvent.click(screen.getByRole("checkbox", { name: /Kettle/ }));
    fireEvent.click(screen.getByRole("button", { name: "Done" }));
    expect(screen.queryByRole("dialog")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Save settings" }));

    await waitFor(() =>
      expect(fetch).toHaveBeenCalledWith(
        "/api/v1/plugins/good/settings",
        expect.objectContaining({ method: "PUT", body: '{"entities":[{"entity":"switch.kettle"}]}' }),
      ),
    );
  });

  it("shows only the layout's widgets, where it puts them", async () => {
    const tile = { plugin: "good", widget: "good", column: 3, row: 2, width: 6, height: 4 };
    serveWith(
      {
        "GET /screen": () =>
          Response.json({ id: null, night: null, pages: [{ id: "l", name: "TV", tiles: [tile], isDefault: true }] }),
      },
      plugin("good", "loaded"),
      plugin("other", "loaded"),
    );
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });

    renderAt("/kiosk");

    const widget = await screen.findByRole("region", { name: "good" });
    expect(widget.style.getPropertyValue("--column")).toBe("3 / span 6");
    expect(screen.queryByRole("region", { name: "other" })).toBeNull();
  });

  it.each([
    ["/", true, "interactive"],
    ["/", false, "read only"],
    ["/kiosk", true, "read only"],
  ])("on %s with interaction allowed: %s, widgets are %s", async (path, canInteract, expected) => {
    serveWith(
      { "GET /session": session({ admin: false, device: { ...paired, canInteract } }) },
      plugin("good", "loaded"),
    );
    vi.mocked(loadRemote).mockResolvedValue({
      default: ({ interactive }: { interactive: boolean }) => <p>{interactive ? "interactive" : "read only"}</p>,
    });

    renderAt(path);

    expect(await screen.findByText(expected)).toBeDefined();
  });

  it("saves a layout with a widget added to it", async () => {
    const fetch = serveWith(
      { "POST /layouts": () => Response.json({ id: "l", name: "New layout", tiles: [], isDefault: true }) },
      plugin("good", "loaded"),
    );
    renderAt("/admin");

    fireEvent.click(await screen.findByRole("link", { name: "New layout" }));
    fireEvent.click(await screen.findByRole("button", { name: "+ Add widget" }));
    fireEvent.click(screen.getByRole("button", { name: "good" }));
    fireEvent.change(screen.getByLabelText("width"), { target: { value: "20" } });
    fireEvent.click(screen.getByRole("button", { name: "Save layout" }));

    const tile = { plugin: "good", widget: "good", column: 1, row: 1, width: 12, height: 3 };
    await vi.waitFor(() =>
      expect(fetch).toHaveBeenCalledWith(
        "/api/v1/layouts",
        expect.objectContaining({ body: JSON.stringify({ name: "New layout", isDefault: true, tiles: [tile] }) }),
      ),
    );
  });

  it("saves only the settings that were changed, keeping unshown secrets", async () => {
    const field = (name: string, kind: string, extra = {}) => ({ name, kind, label: name, secret: false, ...extra });
    const url = { set: true, keep: 0 };
    const fetch = serveWith(
      {
        "GET /plugins/good/settings/schema": () =>
          Response.json([
            field("days", "number"),
            field("calendars", "list", { items: [field("name", "text"), field("url", "text", { secret: true })] }),
          ]),
        "GET /plugins/good/settings": () => Response.json({ days: 10, calendars: [{ name: "Home", url }] }),
        "PUT /plugins/good/settings": () => new Response(null, { status: 204 }),
      },
      plugin("good", "loaded"),
    );
    renderAt("/admin/plugins");

    fireEvent.click(await screen.findByRole("button", { name: "good settings" }));
    fireEvent.change(await screen.findByLabelText("name"), { target: { value: "Work" } });
    fireEvent.click(screen.getByRole("button", { name: "Save settings" }));

    await vi.waitFor(() =>
      expect(fetch).toHaveBeenCalledWith(
        "/api/v1/plugins/good/settings",
        expect.objectContaining({ body: JSON.stringify({ calendars: [{ name: "Work", url }] }) }),
      ),
    );
  });

  it("splits grouped settings into tabs and folds list items", async () => {
    const field = (name: string, kind: string, extra = {}) => ({ name, kind, label: name, secret: false, ...extra });
    serveWith(
      {
        "GET /plugins/good/settings/schema": () =>
          Response.json([
            field("feeds", "list", { group: "Feeds", items: [field("title", "text")] }),
            field("days", "number", { group: "Display" }),
          ]),
        "GET /plugins/good/settings": () => Response.json({ feeds: [{ title: "Home" }, { title: "Work" }] }),
      },
      plugin("good", "loaded"),
    );
    renderAt("/admin/plugins");

    const item = await screen.findByRole("button", { name: "Work" });
    expect(screen.queryByLabelText("title")).toBeNull();
    expect(screen.queryByLabelText("days")).toBeNull();

    fireEvent.click(item);
    expect((screen.getByLabelText("title") as HTMLInputElement).value).toBe("Work");

    fireEvent.click(screen.getByRole("tab", { name: "Display" }));
    expect(screen.getByLabelText("days")).toBeDefined();
  });

  it("gives a widget its own options and lets the layout change them", async () => {
    const tile = { plugin: "good", widget: "good", column: 1, row: 1, width: 4, height: 3 };
    const layout = { id: "l", name: "TV", isDefault: true, tiles: [{ ...tile, options: { format: "12-hour" } }] };
    const field = { name: "format", kind: "choice", label: "Format", choices: ["12-hour", "24-hour"], default: null };
    const fetch = serveWith(
      {
        "GET /layouts": () => Response.json([layout]),
        "GET /plugins/good/settings/widget": () => Response.json([field]),
        "PUT /layouts/l": () => Response.json(layout),
      },
      plugin("good", "loaded"),
    );
    renderAt("/admin");

    fireEvent.click(await screen.findByRole("link", { name: /TV/ }));
    fireEvent.change(await screen.findByLabelText("Format"), { target: { value: "24-hour" } });
    fireEvent.click(screen.getByRole("button", { name: "Save layout" }));

    const body = JSON.stringify({ name: "TV", isDefault: true, tiles: [{ ...tile, options: { format: "24-hour" } }] });
    await vi.waitFor(() => expect(fetch).toHaveBeenCalledWith("/api/v1/layouts/l", expect.objectContaining({ body })));
  });

  it.each([undefined, null])("gives a placed widget without options (%s) an empty set", async (options) => {
    const tile = { plugin: "good", widget: "good", column: 1, row: 1, width: 4, height: 3, options };
    serveWith(
      {
        "GET /screen": () =>
          Response.json({ id: null, night: null, pages: [{ id: "l", name: "TV", tiles: [tile], isDefault: true }] }),
      },
      plugin("good", "loaded"),
    );
    vi.mocked(loadRemote).mockResolvedValue({
      default: ({ settings }: { settings: object }) => <p>{JSON.stringify(settings)}</p>,
    });

    renderAt("/kiosk");

    expect(await screen.findByText("{}")).toBeDefined();
  });

  it("fills a Google connection from the client file", async () => {
    const field = (name: string, kind: string, extra = {}) => ({ name, kind, label: name, secret: false, ...extra });
    const type = {
      id: "google",
      name: "Google account",
      testable: false,
      redirectUri: "http://localhost/api/v1/oauth/callback",
      fields: [field("clientId", "text"), field("clientSecret", "text")],
    };
    const fetch = serveWith({
      "GET /connections": () => Response.json({ types: [type], connections: [] }),
      "POST /connections": () => Response.json({ id: "c1" }),
    });
    renderAt("/admin/connections");

    fireEvent.change(await screen.findByLabelText("Add a connection"), { target: { value: "google" } });
    const file = new File([JSON.stringify({ web: { client_id: "id-1", client_secret: "secret-1" } })], "client.json");
    fireEvent.change(screen.getByLabelText("Client file from Google (JSON)"), { target: { files: [file] } });
    await vi.waitFor(() => expect((screen.getByLabelText("clientId") as HTMLInputElement).value).toBe("id-1"));
    fireEvent.click(screen.getByRole("button", { name: "Save connection" }));

    await vi.waitFor(() =>
      expect(fetch).toHaveBeenCalledWith(
        "/api/v1/connections",
        expect.objectContaining({
          body: JSON.stringify({
            type: "google",
            name: "Google account",
            values: { clientId: "id-1", clientSecret: "secret-1" },
          }),
        }),
      ),
    );
  });

  it("adds a connection from a plugin's settings and chooses it", async () => {
    const field = (name: string, kind: string, extra = {}) => ({ name, kind, label: name, secret: false, ...extra });
    const type = { id: "web-api", name: "Web API", testable: true, fields: [field("url", "text")] };
    const added = { id: "c1", type: "web-api", name: "Grafana", values: {}, usedBy: [] };
    let connections: object[] = [];
    const fetch = serveWith(
      {
        "GET /plugins/good/settings/schema": () =>
          Response.json([field("source", "connection", { choices: ["web-api"] })]),
        "GET /plugins/good/settings": () => Response.json({}),
        "PUT /plugins/good/settings": () => new Response(null, { status: 204 }),
        "GET /connections": () => Response.json({ types: [type], connections }),
        "POST /connections": () => {
          connections = [added];
          return Response.json({ id: "c1" });
        },
      },
      plugin("good", "loaded"),
    );
    renderAt("/admin/plugins");

    fireEvent.click(await screen.findByRole("button", { name: "New connection" }));
    fireEvent.change(screen.getByLabelText("Connection name"), { target: { value: "Grafana" } });
    fireEvent.change(screen.getByLabelText("url"), { target: { value: "http://grafana.test" } });
    fireEvent.click(screen.getByRole("button", { name: "Save connection" }));
    await screen.findByRole("option", { name: "Grafana" });
    fireEvent.click(screen.getByRole("button", { name: "Save settings" }));

    await vi.waitFor(() =>
      expect(fetch).toHaveBeenCalledWith(
        "/api/v1/plugins/good/settings",
        expect.objectContaining({ body: JSON.stringify({ source: "c1" }) }),
      ),
    );
    expect(fetch).toHaveBeenCalledWith(
      "/api/v1/connections",
      expect.objectContaining({
        body: JSON.stringify({ type: "web-api", name: "Grafana", values: { url: "http://grafana.test" } }),
      }),
    );
  });

  it("takes turns where widgets share a spot, and dims overnight", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true, now: new Date("2026-01-01T23:00:00") });
    const tile = { widget: "x", column: 1, row: 1, width: 4, height: 3 };
    const page = {
      id: "l",
      name: "TV",
      isDefault: true,
      regionSeconds: 5,
      tiles: [
        { ...tile, plugin: "good", widget: "good" },
        { ...tile, plugin: "other", widget: "other" },
      ],
    };
    const night = { from: "22:00", to: "06:00", brightness: 25 };
    serveWith(
      { "GET /screen": () => Response.json({ id: null, night, pages: [page] }) },
      plugin("good", "loaded"),
      plugin("other", "loaded"),
    );
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });

    renderAt("/kiosk");

    const first = await screen.findByRole("region", { name: "good" });
    const second = screen.getByRole("region", { name: "other", hidden: true });
    expect(second.className).toContain("invisible");
    expect(first.className).not.toContain("invisible");
    await vi.advanceTimersByTimeAsync(5_000);
    expect(first.className).toContain("invisible");
    expect(screen.getByTestId("night").style.opacity).toBe("0.75");
    vi.useRealTimers();
  });

  describe("on a tablet", () => {
    const tile = { column: 1, row: 1, width: 4, height: 3 };
    const page = (id: string, ...widgets: string[]) => ({
      id,
      name: id,
      isDefault: true,
      regionSeconds: 5,
      pageSeconds: 5,
      tiles: widgets.map((widget) => ({ ...tile, plugin: widget, widget })),
    });
    const open = async (pages: object[], idleSeconds?: number) => {
      serveWith(
        { "GET /screen": () => Response.json({ id: null, night: null, pages, idleSeconds }) },
        plugin("good", "loaded"),
        plugin("other", "loaded"),
      );
      vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });
      renderAt("/tablet");
      return screen.findByRole("region", { name: "good" });
    };

    it("changes a shared spot when asked, not on a timer", async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      const first = await open([page("one", "good", "other")]);
      await vi.advanceTimersByTimeAsync(20_000);
      expect(first.className).not.toContain("invisible");

      fireEvent.click(screen.getByRole("button", { name: "Show other" }));

      expect(first.className).toContain("invisible");
      vi.useRealTimers();
    });

    it("shows another page when asked, not on a timer", async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await open([page("one", "good"), page("two", "other")]);
      await vi.advanceTimersByTimeAsync(20_000);
      expect(screen.queryByRole("region", { name: "other" })).toBeNull();

      fireEvent.click(screen.getByRole("button", { name: "Show two" }));

      expect(await screen.findByRole("region", { name: "other" })).toBeDefined();
      vi.useRealTimers();
    });

    it("goes back to the scheduled page once left alone", async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await open([page("one", "good"), page("two", "other")]);
      fireEvent.click(screen.getByRole("button", { name: "Show two" }));
      expect(await screen.findByRole("region", { name: "other" })).toBeDefined();

      await vi.advanceTimersByTimeAsync(121_000);

      expect(await screen.findByRole("region", { name: "good" })).toBeDefined();
      expect(screen.queryByRole("region", { name: "other" })).toBeNull();
      vi.useRealTimers();
    });

    it("uses the idle time set for the screen", async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await open([page("one", "good"), page("two", "other")], 30);
      fireEvent.click(screen.getByRole("button", { name: "Show two" }));
      expect(await screen.findByRole("region", { name: "other" })).toBeDefined();

      await vi.advanceTimersByTimeAsync(31_000);

      expect(await screen.findByRole("region", { name: "good" })).toBeDefined();
      vi.useRealTimers();
    });

    it("stays where it was left when idle return is never", async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      await open([page("one", "good"), page("two", "other")], 0);
      fireEvent.click(screen.getByRole("button", { name: "Show two" }));
      expect(await screen.findByRole("region", { name: "other" })).toBeDefined();

      await vi.advanceTimersByTimeAsync(600_000);

      expect(screen.getByRole("region", { name: "other" })).toBeDefined();
      vi.useRealTimers();
    });

    it("opens a widget full screen when it is held down", async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      const first = await open([page("one", "good")]);

      fireEvent.pointerDown(first, { clientX: 10, clientY: 10 });
      await vi.advanceTimersByTimeAsync(700);
      const full = await screen.findByRole("dialog", { name: "good full screen" });
      fireEvent.click(screen.getByRole("button", { name: "Close" }));

      expect(full.isConnected).toBe(false);
      vi.useRealTimers();
    });

    it("does not open a widget that was only tapped", async () => {
      vi.useFakeTimers({ shouldAdvanceTime: true });
      const first = await open([page("one", "good")]);

      fireEvent.pointerDown(first, { clientX: 10, clientY: 10 });
      await vi.advanceTimersByTimeAsync(200);
      fireEvent.pointerUp(first);
      await vi.advanceTimersByTimeAsync(700);

      expect(screen.queryByRole("dialog")).toBeNull();
      vi.useRealTimers();
    });
  });

  it("wakes a sleeping tablet that is tapped", async () => {
    const tile = { plugin: "good", widget: "good", column: 1, row: 1, width: 4, height: 3 };
    const fetch = serveWith(
      {
        "GET /session": session({ admin: false, device: { ...paired, canInteract: true } }),
        "GET /screen": () =>
          Response.json({ id: "d", night: null, pages: [{ id: "l", name: "TV", tiles: [tile], isDefault: true }] }),
        "POST /screen/wake": () => new Response(null, { status: 204 }),
      },
      plugin("good", "loaded"),
    );
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });
    renderAt("/tablet");
    await screen.findByRole("region", { name: "good" });
    FakeEventSource.screen.state({ notices: [], page: null, asleep: true });

    fireEvent.click(await screen.findByTestId("asleep"));

    await vi.waitFor(() =>
      expect(fetch).toHaveBeenCalledWith("/api/v1/screen/wake", expect.objectContaining({ method: "POST" })),
    );
  });

  it("shows the backgrounds chosen for the screen", async () => {
    serveWith({ "GET /screen": () => Response.json({ id: "d", pages: [], night: null, background: "snow,lights" }) });

    renderAt("/kiosk");

    expect(await screen.findByTestId("background-snow")).toBeDefined();
    expect(screen.getByTestId("background-lights")).toBeDefined();
  });

  it("rests the background during its off hours", async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true, now: new Date("2026-01-01T06:59:00") });
    const backgroundOff = { from: "23:00", to: "07:00" };
    serveWith({
      "GET /screen": () => Response.json({ id: "d", pages: [], night: null, background: "snow", backgroundOff }),
    });

    renderAt("/kiosk");

    await vi.waitFor(() => expect(fetch).toHaveBeenCalledWith("/api/v1/screen", expect.anything()));
    expect(screen.queryByTestId("background-snow")).toBeNull();
    await vi.advanceTimersByTimeAsync(65_000);
    expect(screen.getByTestId("background-snow")).toBeDefined();
    vi.useRealTimers();
  });

  it("wears the theme chosen for the screen", async () => {
    serveWith({ "GET /screen": () => Response.json({ id: "d", pages: [], night: null, theme: "light" }) });
    renderAt("/kiosk");

    await vi.waitFor(() => expect(document.documentElement.dataset.theme).toBe("light"));
  });

  it("shows a notice over the widgets until it is taken down", async () => {
    serveWith({}, plugin("good", "loaded"));
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });
    renderAt("/kiosk");
    await screen.findByRole("region", { name: "good" });

    const notice = {
      id: "n",
      title: "Someone at the door",
      message: null,
      level: "alert",
      camera: null,
      endsAt: null,
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    };
    FakeEventSource.screen.state({ notices: [notice], page: null, asleep: false });
    expect(screen.getByRole("alertdialog", { name: "Someone at the door" })).toBeDefined();
    expect(screen.queryByRole("button", { name: "Dismiss" })).toBeNull();

    FakeEventSource.screen.state({ notices: [], page: null, asleep: true });
    expect(screen.queryByRole("alertdialog")).toBeNull();
    expect(screen.getByTestId("asleep")).toBeDefined();
  });

  it("sends a timer from the phone", async () => {
    const fetch = serveWith(
      { "GET /notices": () => Response.json([]), "POST /notices": () => Response.json({ id: "n" }) },
      plugin("good", "loaded"),
    );
    renderAt("/control");

    fireEvent.click(await screen.findByRole("button", { name: "10 min timer" }));

    const body = JSON.stringify({ title: "Timer", timer: 600, screen: null });
    await vi.waitFor(() => expect(fetch).toHaveBeenCalledWith("/api/v1/notices", expect.objectContaining({ body })));
  });

  it("uploads a plugin and offers the restart that installs it", async () => {
    let waiting = false;
    const fetch = serveWith({
      "GET /plugins/packages": () =>
        Response.json({
          uploadAllowed: true,
          packages: waiting ? [{ id: "extra", version: "2.0.0", state: "pending-install" }] : [],
        }),
      "POST /plugins/packages": () => {
        waiting = true;
        return Response.json({ id: "extra" });
      },
    });
    renderAt("/admin/plugins");

    const file = new File(["x"], "extra.zip");
    fireEvent.change(await screen.findByLabelText(/Add a plugin/), { target: { files: [file] } });

    expect(await screen.findByRole("button", { name: "Restart now" })).toBeDefined();
    expect(fetch).toHaveBeenCalledWith(
      "/api/v1/plugins/packages",
      expect.objectContaining({ body: file, headers: { "Content-Type": "application/zip" } }),
    );
  });

  it("offers a newer version of a plugin from a feed, and installs it", async () => {
    const fetch = serveWith({
      "GET /plugins/packages": () =>
        Response.json({
          uploadAllowed: true,
          packages: [{ id: "extra", version: "1.0.0", state: "installed", packageId: "Acme.Extra", feed: "f" }],
        }),
      "GET /connections": () => Response.json({ types: [], connections: [] }),
      "GET /plugins/packages/versions?feed=f&package=Acme.Extra": () =>
        Response.json({ versions: ["1.0.0", "1.2.0", "2.0.0-beta.1"], error: null }),
      "POST /plugins/packages/install": () => Response.json({ id: "extra" }),
    });
    renderAt("/admin/plugins");

    expect(await screen.findByText("1.2.0 available")).toBeDefined();
    fireEvent.click(screen.getByRole("button", { name: "Install Acme.Extra" }));

    const body = JSON.stringify({ feed: "f", package: "Acme.Extra", version: "1.2.0" });
    await waitFor(() =>
      expect(fetch).toHaveBeenCalledWith("/api/v1/plugins/packages/install", expect.objectContaining({ body })),
    );
  });

  it("draws a list widget itself, without loading a remote", async () => {
    vi.mocked(loadRemote).mockClear();
    serve({ ...plugin("countdown", "loaded"), widgets: [{ id: "countdown", kind: "list" }] as never });
    renderAt("/kiosk");
    await screen.findByLabelText("countdown");

    FakeEventSource.last.push({
      id: "countdown",
      data: { title: "Coming up", items: [{ title: "Holiday", value: "3 days" }] },
      stale: false,
      error: null,
      updatedAt: null,
    });

    expect(await screen.findByText("Holiday")).toBeDefined();
    expect(screen.getByText("3 days")).toBeDefined();
    expect(loadRemote).not.toHaveBeenCalled();
  });

  it("previews the real widgets in the layout editor, one of those sharing a spot", async () => {
    const at = { column: 1, row: 1, width: 4, height: 3 };
    const tiles = [
      { plugin: "good", widget: "good", ...at },
      { plugin: "other", widget: "other", ...at },
    ];
    serveWith(
      { "GET /layouts": () => Response.json([{ id: "l", name: "TV", isDefault: true, tiles }]) },
      plugin("good", "loaded"),
      plugin("other", "loaded"),
    );
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });
    renderAt("/admin");

    fireEvent.click(await screen.findByRole("link", { name: "TV (default)" }));

    expect(await screen.findByRole("region", { name: "good" })).toBeDefined();
    expect(screen.getAllByTestId("tile")).toHaveLength(1);
    expect(screen.getByRole("region", { name: "good" }).className).not.toContain("hidden");
    expect(screen.getByRole("region", { name: "other" }).className).toContain("hidden");
  });

  const openLayout = async (tiles: object[]) => {
    const layout = { id: "l", name: "TV", isDefault: true, tiles };
    serveWith(
      { "GET /layouts": () => Response.json([layout]), "PUT /layouts/l": () => Response.json(layout) },
      plugin("good", "loaded"),
      plugin("other", "loaded"),
    );
    vi.mocked(loadRemote).mockResolvedValue({ default: Greeting });
    renderAt("/admin");
    fireEvent.click(await screen.findByRole("link", { name: "TV (default)" }));
    await screen.findByRole("region", { name: "good" });
  };

  const value = (name: string) => (screen.getByRole("spinbutton", { name }) as HTMLInputElement).value;

  it("pairs a widget dropped on another, moves the pair together and splits it", async () => {
    vi.spyOn(HTMLElement.prototype, "getBoundingClientRect").mockReturnValue({ width: 1200, height: 800 } as DOMRect);
    await openLayout([
      { plugin: "good", widget: "good", column: 1, row: 1, width: 4, height: 3 },
      { plugin: "other", widget: "other", column: 7, row: 1, width: 4, height: 5 },
    ]);
    const [first] = screen.getAllByTestId("tile");

    fireEvent.pointerDown(first, { clientX: 0, clientY: 0 });
    fireEvent.pointerMove(first, { clientX: 600, clientY: 100 });
    fireEvent.pointerUp(first);

    expect(screen.getAllByTestId("tile")).toHaveLength(1);
    expect(screen.getByText("good ⟳ other")).toBeDefined();
    expect([value("column"), value("height")]).toEqual(["7", "5"]);

    fireEvent.change(screen.getByRole("spinbutton", { name: "column" }), { target: { value: "2" } });
    expect(screen.getAllByTestId("tile")).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Give it its own spot" }));
    expect(screen.getAllByTestId("tile")).toHaveLength(2);
    vi.restoreAllMocks();
  });

  it("moves a widget already on the page into the spot it is to share, with its options", async () => {
    await openLayout([
      { plugin: "good", widget: "good", column: 1, row: 1, width: 4, height: 3 },
      { plugin: "other", widget: "other", column: 7, row: 1, width: 4, height: 5, options: { a: "b" } },
    ]);

    fireEvent.click(screen.getByRole("button", { name: "Take turns with…" }));
    fireEvent.click(screen.getByRole("button", { name: "other" }));

    expect(screen.getAllByTestId("tile")).toHaveLength(1);
    expect(screen.getByRole("group", { name: "Widgets in this spot" }).children).toHaveLength(2);
    expect([value("column"), value("height")]).toEqual(["1", "3"]);
  });

  it("says when the server is unreachable", async () => {
    vi.stubGlobal("EventSource", FakeEventSource);
    vi.stubGlobal("fetch", async () => Promise.reject(new Error("offline")));

    renderAt("/kiosk");

    expect(await screen.findByText("server unreachable")).toBeDefined();
  });
});
