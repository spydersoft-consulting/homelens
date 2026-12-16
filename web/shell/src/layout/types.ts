export const COLUMNS = 12;
export const ROWS = 8;
export const SIZES = [60, 70, 80, 90, 100, 115, 130, 150];

export interface Tile {
  plugin: string;
  widget: string;
  column: number;
  row: number;
  width: number;
  height: number;
  options?: Record<string, unknown> | null;
  /** Percent the widget is drawn at. */
  scale?: number;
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
  background?: string | null;
  backgroundOff?: { from: string; to: string } | null;
  idleSeconds?: number | null;
  scale?: number | null;
}

const clamp = (value: number, low: number, high: number) => Math.min(Math.max(value, low), high);

export type Area = Pick<Tile, "column" | "row" | "width" | "height">;

/** Widgets with the same spot take turns in it. */
export const spot = (area: Area) => `${area.column}/${area.row}/${area.width}/${area.height}`;

/** The tile, occupying an area. */
export const at = (tile: Tile, { column, row, width, height }: Area): Tile => ({ ...tile, column, row, width, height });

const overlap = (a: Area, b: Area) =>
  a.column < b.column + b.width &&
  b.column < a.column + a.width &&
  a.row < b.row + b.height &&
  b.row < a.row + a.height;

/** Somewhere no widget is, at the wanted size if there is room for it and smaller if not. */
export function freeArea(tiles: Tile[], wanted: Area): Area | undefined {
  const sizes = [wanted, { width: 4, height: 2 }, { width: 2, height: 2 }, { width: 1, height: 1 }];
  for (const { width, height } of sizes) {
    for (let row = 1; row <= ROWS - height + 1; row++) {
      for (let column = 1; column <= COLUMNS - width + 1; column++) {
        const area = { column, row, width, height };
        if (!tiles.some((tile) => overlap(tile, area))) return area;
      }
    }
  }
}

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
