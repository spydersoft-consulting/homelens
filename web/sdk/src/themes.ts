export const THEMES = ["dark", "black", "light", "midnight", "forest", "autumn", "festive", "frost", "paper"] as const;

export type ThemeName = (typeof THEMES)[number];
