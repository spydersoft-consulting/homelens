import { formatMoney as money } from "@spydersoft/homelens-sdk/format";
import { Change } from "./Change";
import type { StocksData } from "./types";

const SECONDS_PER_QUOTE = 8;

/** One line that runs from right to left, for a strip along the top or bottom of a screen. */
export function Ticker({ data, moving, speed }: { data: StocksData; moving: boolean; speed: number }) {
  const seconds = (data.quotes.length * SECONDS_PER_QUOTE) / speed;
  // Two copies, each at least as wide as the card, follow one another without a gap.
  const copy = (repeat: boolean) => (
    <ul
      aria-hidden={repeat || undefined}
      className="flex min-w-full shrink-0 items-baseline justify-around gap-14 pr-14 text-3xl whitespace-nowrap"
      style={moving ? { animation: `stocks-ticker ${seconds}s linear infinite` } : undefined}
    >
      {data.quotes.map((quote) => (
        <li key={quote.symbol} className="flex items-baseline gap-3">
          <strong>{quote.symbol}</strong>
          <span>{money(quote.price, quote.currency)}</span>
          <span className="text-xl">
            <Change value={quote.change} percent={quote.changePercent} />
          </span>
          {quote.value !== null && <span className="ml-3 text-muted">{money(quote.value, quote.currency)}</span>}
          {quote.gain !== null && (
            <span className="text-xl">
              <Change value={quote.gain} percent={quote.gainPercent} />
            </span>
          )}
        </li>
      ))}
      {data.problems.map((problem) => (
        <li key={problem} className="text-warn">
          {problem}
        </li>
      ))}
    </ul>
  );

  return (
    <div className="flex h-full items-center overflow-hidden">
      {copy(false)}
      {moving && copy(true)}
    </div>
  );
}
