/** Version of the contract between the shell and plugin remotes. */
export const CONTRACT_VERSION = 1;

export type AnimationLevel = "none" | "reduced" | "full";

export interface WidgetProps<TData = unknown, TSettings = unknown> {
  data: TData | undefined;
  stale: boolean;
  settings: TSettings;
  size: { width: number; height: number };
  animation: AnimationLevel;
}
