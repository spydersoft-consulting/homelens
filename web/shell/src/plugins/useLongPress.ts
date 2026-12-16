import { useRef, type MouseEvent, type PointerEvent } from "react";

const HOLD_MS = 600;
const SLOP_PX = 12;

/** Handlers that call back when a finger or pointer rests on the element, and swallow the tap that follows. */
export function useLongPress(onLongPress: (() => void) | undefined) {
  const press = useRef({ timer: 0, x: 0, y: 0, fired: false });
  if (!onLongPress) return {};

  const cancel = () => window.clearTimeout(press.current.timer);
  return {
    onPointerDown: (event: PointerEvent) => {
      cancel();
      press.current.fired = false;
      press.current.x = event.clientX;
      press.current.y = event.clientY;
      press.current.timer = window.setTimeout(() => {
        press.current.fired = true;
        navigator.vibrate?.(20);
        onLongPress();
      }, HOLD_MS);
    },
    onPointerMove: (event: PointerEvent) => {
      if (Math.hypot(event.clientX - press.current.x, event.clientY - press.current.y) > SLOP_PX) cancel();
    },
    onPointerUp: cancel,
    onPointerCancel: cancel,
    onPointerLeave: cancel,
    onClickCapture: (event: MouseEvent) => {
      if (!press.current.fired) return;
      press.current.fired = false;
      event.stopPropagation();
      event.preventDefault();
    },
    onContextMenu: (event: MouseEvent) => event.preventDefault(),
  };
}
