import { Note } from "@spydersoft/homelens-sdk/ui";
import { useLayoutEffect, useRef, useState, type ReactNode } from "react";

const PIXELS_PER_SECOND = 30;
/** The card's padding and the space between rows, as the classes below draw them. */
const PADDING = 24;
const ROW_GAP = 12;

interface Props {
  items: { key: string; row: ReactNode }[];
  problems: string[];
  /** Times the usual rate. */
  speed: number;
}

/** A list that, when it is too tall for its card, runs upwards in an endless loop. */
export function Loop({ items, problems, speed }: Props) {
  const box = useRef<HTMLDivElement>(null);
  /** How long one pass takes; 0 while the list fits. */
  const [seconds, setSeconds] = useState(0);

  useLayoutEffect(() => {
    const element = box.current!;
    const list = element.querySelector("ul")!;
    const measure = () => {
      // Nothing to measure while another widget has the spot.
      if (!list.offsetHeight || !element.clientHeight) return;
      const fits = list.offsetHeight - ROW_GAP + 2 * PADDING <= element.clientHeight;
      setSeconds(fits ? 0 : list.offsetHeight / PIXELS_PER_SECOND);
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    observer.observe(list);
    return () => observer.disconnect();
  }, []);

  const copy = (repeat: boolean) => (
    <ul
      aria-hidden={repeat || undefined}
      className="space-y-3 pb-3"
      style={seconds ? { animation: `stocks-loop ${seconds / speed}s linear infinite` } : undefined}
    >
      {items.map((item) => (
        <li key={item.key}>{item.row}</li>
      ))}
      {problems.map((problem) => (
        <li key={problem}>
          <Note tone="warn">{problem}</Note>
        </li>
      ))}
    </ul>
  );

  return (
    <div ref={box} className={`h-full overflow-hidden px-6 ${seconds ? "" : "py-6"}`}>
      {copy(false)}
      {seconds > 0 && copy(true)}
    </div>
  );
}
