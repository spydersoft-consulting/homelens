export interface Series {
  name: string;
  points: [number, number | null][];
}

export interface ChartData {
  name: string;
  style: "line" | "stat" | "gauge" | "states";
  unit: string;
  warn: number | null;
  critical: number | null;
  max: number | null;
  from: number;
  to: number;
  step: number;
  series: Series[];
  hidden: number;
  problem: string | null;
}

export interface ChartsData {
  charts: ChartData[];
}
