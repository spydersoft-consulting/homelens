export interface Quote {
  symbol: string;
  name: string;
  currency: string | null;
  price: number;
  change: number;
  changePercent: number;
  value: number | null;
  gain: number | null;
  gainPercent: number | null;
}

export interface StocksData {
  quotes: Quote[];
  problems: string[];
}

export interface History {
  symbol: string;
  points: { time: string; close: number }[];
}
