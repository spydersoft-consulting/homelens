import { act, cleanup, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useResource } from "./useResource";

// A response whose headers arrive but whose body does not, until the request is aborted.
const stalled = (signal: AbortSignal) => ({
  ok: true,
  status: 200,
  json: () => new Promise((_, reject) => signal.addEventListener("abort", () => reject(signal.reason))),
});

describe("useResource", () => {
  beforeEach(() => {
    vi.useFakeTimers();
    // Safari before 16 does not have it.
    vi.spyOn(AbortSignal, "timeout").mockImplementation(() => {
      throw new TypeError("AbortSignal.timeout is not a function");
    });
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it("gives up on a body that never arrives, then asks again", async () => {
    const fetch = vi
      .fn()
      .mockImplementationOnce(async (_: string, { signal }: RequestInit) => stalled(signal!))
      .mockImplementation(async () => Response.json({ name: "TV" }));
    vi.stubGlobal("fetch", fetch);

    const { result } = renderHook(() => useResource<{ name: string }>("/screen"));
    await act(() => vi.advanceTimersByTimeAsync(9_999));
    expect(result.current.unreachable).toBe(false);

    await act(() => vi.advanceTimersByTimeAsync(1));
    expect(result.current.unreachable).toBe(true);

    await act(() => vi.advanceTimersByTimeAsync(10_000));
    expect(result.current.data).toEqual({ name: "TV" });
    expect(result.current.unreachable).toBe(false);
  });

  it("leaves no deadline behind once answered", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn(async () => Response.json({})),
    );

    renderHook(() => useResource("/screen"));
    await act(() => vi.advanceTimersByTimeAsync(0));

    expect(vi.getTimerCount()).toBe(0);
  });
});
