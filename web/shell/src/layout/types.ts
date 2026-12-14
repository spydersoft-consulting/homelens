export const COLUMNS = 12;
export const ROWS = 8;

export interface Tile {
  plugin: string;
  widget: string;
  column: number;
  row: number;
  width: number;
  height: number;
  options?: Record<string, unknown> | null;
}

export interface Layout {
  id: string;
  name: string;
  tiles: Tile[];
  isDefault: boolean;
  from?: string | null;
  to?: string | null;
  pageSeconds?: number;
  regionSeconds?: number;
}

export interface Screen {
  id: string | null;
  pages: Layout[];
  night: { from: string; to: string; brightness: number } | null;
  theme?: string | null;
}

const clamp = (value: number, low: number, high: number) => Math.min(Math.max(value, low), high);

/** Keeps a widget inside the grid. */
export const fit = (tile: Tile): Tile => {
  const width = clamp(tile.width, 1, COLUMNS);
  const height = clamp(tile.height, 1, ROWS);
  return {
    ...tile,
    width,
    height,
    column: clamp(tile.column, 1, COLUMNS - width + 1),
    row: clamp(tile.row, 1, ROWS - height + 1),
  };
};
