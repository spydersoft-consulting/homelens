import type { AnimationLevel } from "@spydersoft/homelens-sdk";

export const DEFAULT_PROFILE = "4k30";

/**
 * What a kiosk page does for the display it is on. All are laid out at 1920x1080; the display mode and scale are
 * set on the device (kiosk/homelens-kiosk.sh).
 */
export const displayProfiles: Record<string, { animation: AnimationLevel }> = {
  "1080p60": { animation: "full" },
  "4k30": { animation: "reduced" },
  // Not measured on a Pi yet.
  "4k60": { animation: "reduced" },
};
