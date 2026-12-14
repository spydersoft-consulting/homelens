import { THEMES } from "@spydersoft/homelens-sdk/themes";
import { useEffect } from "react";

/** The screen's theme, or the one asked for with ?theme= in the address. */
export function useTheme(chosen: string | null | undefined) {
  useEffect(() => {
    const asked = new URLSearchParams(location.search).get("theme");
    const theme = THEMES.find((name) => name === asked) ?? THEMES.find((name) => name === chosen) ?? "dark";
    document.documentElement.dataset.theme = theme;
    return () => {
      delete document.documentElement.dataset.theme;
    };
  }, [chosen]);
}
