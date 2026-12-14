import { useEffect, type RefObject } from "react";

const TICK_MS = 40;
/** How long it rests at the top and at the bottom. */
const REST_TICKS = 4_000 / TICK_MS;
const DOWN = 1;
const UP = 8;

/** Scrolls what does not fit slowly to its end and back, over and over, on a screen nobody touches. */
export function useAutoScroll(ref: RefObject<HTMLElement | null>, enabled: boolean) {
  useEffect(() => {
    const element = ref.current;
    if (!enabled || !element) return;
    // Kept here because the element rounds its own position.
    let position = 0;
    let rest = REST_TICKS;
    let step = DOWN;

    const timer = setInterval(() => {
      const end = element.scrollHeight - element.clientHeight;
      // Fits, or is hidden while another widget has the spot: start again from the top.
      if (end <= 1 || getComputedStyle(element).visibility === "hidden") {
        position = element.scrollTop = 0;
        rest = REST_TICKS;
        step = DOWN;
        return;
      }
      if (rest > 0) {
        rest--;
        return;
      }
      position = Math.min(Math.max(position + step, 0), end);
      element.scrollTop = position;
      if ((step > 0 && position === end) || (step < 0 && position === 0)) {
        step = step > 0 ? -UP : DOWN;
        rest = REST_TICKS;
      }
    }, TICK_MS);
    return () => clearInterval(timer);
  }, [ref, enabled]);
}
