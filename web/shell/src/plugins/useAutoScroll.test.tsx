import { cleanup, render } from "@testing-library/react";
import { useRef } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useAutoScroll } from "./useAutoScroll";

function Box({ enabled }: { enabled: boolean }) {
  const ref = useRef<HTMLDivElement>(null);
  useAutoScroll(ref, enabled);
  return <div ref={ref} data-testid="box" />;
}

const sized = (enabled: boolean, scrollHeight: number) => {
  const box = render(<Box enabled={enabled} />).getByTestId("box");
  Object.defineProperties(box, { scrollHeight: { value: scrollHeight }, clientHeight: { value: 100 } });
  return box;
};

describe("useAutoScroll", () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => {
    cleanup();
    vi.useRealTimers();
  });

  it("rests, scrolls to the end, rests and comes back", () => {
    const box = sized(true, 150);

    vi.advanceTimersByTime(4_000);
    expect(box.scrollTop).toBe(0);
    vi.advanceTimersByTime(2_000);
    expect(box.scrollTop).toBe(50);
    vi.advanceTimersByTime(4_000 + 7 * 40);
    expect(box.scrollTop).toBe(0);
  });

  it.each([
    [false, 150],
    [true, 100],
  ])("stays put when enabled is %s and the content is %s high", (enabled, height) => {
    const box = sized(enabled, height);

    vi.advanceTimersByTime(20_000);

    expect(box.scrollTop).toBe(0);
  });
});
