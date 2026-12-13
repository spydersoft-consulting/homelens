import { loadRemote } from "@module-federation/runtime";
import { cleanup, render, screen } from "@testing-library/react";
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

const serve = (...plugins: ReturnType<typeof plugin>[]) =>
  vi.stubGlobal("fetch", async (url: string) =>
    Response.json(url === "/api/plugins" ? plugins : { greeting: "from the server" }),
  );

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

  it.each(["/", "/kiosk"])("shows loaded widgets with their data on %s", async (path) => {
    serve(plugin("good", "loaded"), plugin("bad", "failed", "assembly file not found"));
    vi.mocked(loadRemote).mockResolvedValue({
      default: ({ data }: { data?: { greeting: string } }) => <p>widget {data?.greeting}</p>,
    });

    renderAt(path);

    expect(await screen.findByText("widget from the server")).toBeDefined();
    expect(screen.queryByText("assembly file not found")).toBeNull();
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
    vi.stubGlobal("fetch", async () => Promise.reject(new Error("offline")));

    renderAt("/kiosk");

    expect(await screen.findByText("server unreachable")).toBeDefined();
  });
});
