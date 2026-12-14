import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { formatMoney as money } from "@spydersoft/homelens-sdk/format";
import { Chip, Note, Panel } from "@spydersoft/homelens-sdk/ui";
import { useEffect, useState } from "react";
import { Change } from "./Change";
import { Chart } from "./Chart";
import { Loop } from "./Loop";
import "./styles.css";
import { Ticker } from "./Ticker";
import type { History, Quote, StocksData } from "./types";

type Props = Pick<
  WidgetProps<StocksData, { style?: "list" | "ticker"; speed?: keyof typeof SPEEDS }>,
  "data" | "interactive" | "detail" | "settings" | "animation"
>;

const SPEEDS = { slow: 0.5, normal: 1, fast: 2 };

const RANGES = ["1m", "6m", "1y", "5y"];

function Row({ quote }: { quote: Quote }) {
  return (
    <span className="grid grid-cols-[1fr_auto_auto] items-baseline gap-x-4">
      <span className="min-w-0">
        <span className="block text-2xl">{quote.symbol}</span>
        <span className="block truncate text-base text-muted">{quote.name}</span>
      </span>
      <span className="text-right">
        <span className="block text-2xl">{money(quote.price, quote.currency)}</span>
        <span className="block text-base">
          <Change value={quote.change} percent={quote.changePercent} />
        </span>
      </span>
      <span className="min-w-28 text-right">
        {quote.value !== null && <span className="block text-2xl">{money(quote.value, quote.currency)}</span>}
        {quote.gain !== null && (
          <span className="block text-base">
            <Change value={quote.gain} percent={quote.gainPercent} />
          </span>
        )}
      </span>
    </span>
  );
}

function Detail({ quote, detail, onClose }: { quote: Quote; detail: Props["detail"]; onClose: () => void }) {
  const [range, setRange] = useState("6m");
  const [history, setHistory] = useState<{ range: string; points?: History["points"] }>();

  useEffect(() => {
    let cancelled = false;
    detail<History>(`${quote.symbol}:${range}`).then(
      (result) => !cancelled && setHistory({ range, points: result.points }),
      () => !cancelled && setHistory({ range }),
    );
    return () => {
      cancelled = true;
    };
  }, [detail, quote.symbol, range]);

  return (
    <Panel className="space-y-3">
      <button className="w-full text-left" aria-label="Back to all prices" onClick={onClose}>
        <Row quote={quote} />
      </button>
      <div className="flex gap-2">
        {RANGES.map((option) => (
          <Chip key={option} pressed={option === range} onPress={() => setRange(option)}>
            {option}
          </Chip>
        ))}
      </div>
      {history?.range !== range ? (
        <Note>Loading…</Note>
      ) : history.points ? (
        <Chart points={history.points} currency={quote.currency} />
      ) : (
        <Note tone="warn">No history right now</Note>
      )}
    </Panel>
  );
}

export default function Widget({ data, interactive, detail, settings, animation }: Props) {
  const [open, setOpen] = useState<string>();
  if (!data) return null;
  const speed = SPEEDS[settings.speed ?? "normal"] ?? 1;
  if (settings.style === "ticker") return <Ticker data={data} moving={animation !== "none"} speed={speed} />;

  const selected = interactive ? data.quotes.find((q) => q.symbol === open) : undefined;
  if (selected) return <Detail quote={selected} detail={detail} onClose={() => setOpen(undefined)} />;

  // On a screen nobody touches, what does not fit keeps moving one way instead of going back.
  if (!interactive && animation !== "none") {
    const items = data.quotes.map((quote) => ({ key: quote.symbol, row: <Row quote={quote} /> }));
    return <Loop items={items} problems={data.problems} speed={speed} />;
  }

  return (
    <Panel>
      <ul className="space-y-3">
        {data.quotes.map((quote) => (
          <li key={quote.symbol}>
            {interactive ? (
              <button className="block w-full text-left" onClick={() => setOpen(quote.symbol)}>
                <Row quote={quote} />
              </button>
            ) : (
              <Row quote={quote} />
            )}
          </li>
        ))}
      </ul>
      {data.problems.map((problem) => (
        <Note key={problem} tone="warn">
          {problem}
        </Note>
      ))}
    </Panel>
  );
}
