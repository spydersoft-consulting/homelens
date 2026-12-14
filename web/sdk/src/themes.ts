export const THEMES = ["dark", "black", "light"] as const;

export type ThemeName = (typeof THEMES)[number];
