import { Note } from "@spydersoft/homelens-sdk/ui";
import { useLayoutEffect, useRef, useState, type ReactNode } from "react";

const SECONDS_PER_COLUMN = 12;
/** The card's padding, the space between rows and the widest a column gets, as the classes below draw them. */
const PADDING = 24;
const ROW_GAP = 12;
const COLUMN = 416;

interface Props {
  items: { key: string; row: ReactNode }[];
  problems: string[];
}

/** A list that, when it is too tall for its card, breaks into columns that run sideways in an endless loop. */
export function Sideways({ items, problems }: Props) {
  const box = useRef<HTMLDivElement>(null);
  const [fit, setFit] = useState({ rows: Infinity, width: COLUMN });

  useLayoutEffect(() => {
    const element = box.current!;
    const measure = () => {
      const row = element.querySelector("li")?.offsetHeight;
      // Nothing to measure while another widget has the spot.
      if (!row || !element.clientHeight) return;
      const rows = Math.max(1, Math.floor((element.clientHeight - 2 * PADDING + ROW_GAP) / (row + ROW_GAP)));
      const width = Math.min(COLUMN, element.clientWidth - 2 * PADDING);
      setFit((old) => (old.rows === rows && old.width === width ? old : { rows, width }));
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    return () => observer.disconnect();
  }, [items.length]);

  const warnings = problems.map((problem) => (
    <Note key={problem} tone="warn">
      {problem}
    </Note>
  ));
  const rows = (list: Props["items"]) => list.map((item) => <li key={item.key}>{item.row}</li>);

  if (items.length <= fit.rows) {
    return (
      <div ref={box} className="h-full overflow-hidden p-6">
        <ul className="space-y-3">{rows(items)}</ul>
        {warnings}
      </div>
    );
  }

  const columns = Math.ceil(items.length / fit.rows);
  // Two copies follow one another without a gap.
  const copy = (repeat: boolean) => (
    <ul
      aria-hidden={repeat || undefined}
      className="grid min-w-full shrink-0 grid-flow-col content-start gap-x-12 gap-y-3 pr-12"
      style={{
        gridTemplateRows: `repeat(${fit.rows}, auto)`,
        gridAutoColumns: fit.width,
        animation: `stocks-ticker ${columns * SECONDS_PER_COLUMN}s linear infinite`,
      }}
    >
      {rows(items)}
    </ul>
  );

  return (
    <div ref={box} className="h-full overflow-hidden py-6">
      <div className="flex pl-6">
        {copy(false)}
        {copy(true)}
      </div>
      <div className="px-6">{warnings}</div>
    </div>
  );
}
