export const BACKGROUNDS = ["snow", "lights", "stars", "fireflies", "leaves", "confetti"] as const;

export type BackgroundName = (typeof BACKGROUNDS)[number];
