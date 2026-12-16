import { useRef, type PointerEvent } from "react";

const DISTANCE_PX = 100;
const WITHIN_MS = 800;

/** Handlers that report a quick sideways stroke: -1 for leftwards, 1 for rightwards. */
export function useSwipe(onSwipe: ((direction: -1 | 1) => void) | undefined) {
  const start = useRef({ x: 0, y: 0, at: 0 });
  if (!onSwipe) return {};

  return {
    onPointerDown: (event: PointerEvent) => {
      start.current = { x: event.clientX, y: event.clientY, at: Date.now() };
    },
    onPointerUp: (event: PointerEvent) => {
      const dx = event.clientX - start.current.x;
      const dy = event.clientY - start.current.y;
      if (Math.abs(dx) > DISTANCE_PX && Math.abs(dy) < Math.abs(dx) / 2 && Date.now() - start.current.at < WITHIN_MS) {
        onSwipe(dx < 0 ? -1 : 1);
      }
    },
  };
}
