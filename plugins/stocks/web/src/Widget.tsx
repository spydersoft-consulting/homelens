import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { useEffect, useState } from "react";
import { Chart } from "./Chart";
import "./styles.css";
import { money, type History, type Quote, type StocksData } from "./types";

type Props = Pick<WidgetProps<StocksData>, "data" | "interactive" | "detail">;

const RANGES = ["1m", "6m", "1y", "5y"];

function Change({ value, percent }: { value: number; percent: number | null }) {
  return (
    <span>
      <span aria-hidden="true" className={value < 0 ? "text-red-400" : "text-emerald-400"}>
        {value < 0 ? "▼ " : "▲ "}
      </span>
      {value < 0 ? "−" : "+"}
      {percent === null ? Math.abs(value).toFixed(2) : `${Math.abs(percent).toFixed(1)}%`}
    </span>
  );
}

function Row({ quote }: { quote: Quote }) {
  return (
    <span className="grid grid-cols-[1fr_auto_auto] items-baseline gap-x-4">
      <span className="min-w-0">
        <span className="block text-2xl">{quote.symbol}</span>
        <span className="block truncate text-base opacity-60">{quote.name}</span>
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
    <div className="space-y-3">
      <button className="w-full text-left" aria-label="Back to all prices" onClick={onClose}>
        <Row quote={quote} />
      </button>
      <div className="flex gap-2">
        {RANGES.map((option) => (
          <button
            key={option}
            className={`rounded-lg px-4 py-2 ${option === range ? "bg-slate-600" : "bg-slate-800"}`}
            aria-pressed={option === range}
            onClick={() => setRange(option)}
          >
            {option}
          </button>
        ))}
      </div>
      {history?.range !== range ? (
        <p className="opacity-60">Loading…</p>
      ) : history.points ? (
        <Chart points={history.points} currency={quote.currency} />
      ) : (
        <p className="text-amber-400">No history right now</p>
      )}
    </div>
  );
}

export default function Widget({ data, interactive, detail }: Props) {
  const [open, setOpen] = useState<string>();
  if (!data) return null;

  const selected = interactive ? data.quotes.find((q) => q.symbol === open) : undefined;
  if (selected) return <Detail quote={selected} detail={detail} onClose={() => setOpen(undefined)} />;

  return (
    <div>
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
        <p key={problem} className="text-lg text-amber-400">
          {problem}
        </p>
      ))}
    </div>
  );
}
