/** Version of the contract between the shell and plugin remotes. */
export const CONTRACT_VERSION = 1;

export type AnimationLevel = "none" | "reduced" | "full";

export interface WidgetProps<TData = unknown, TSettings = unknown> {
  data: TData | undefined;
  stale: boolean;
  settings: TSettings;
  size: { width: number; height: number };
  animation: AnimationLevel;
  /** Whether a person at this view may tap things. A widget never takes input when false. */
  interactive: boolean;
  /** Asks the plugin to do something. Rejects with a message to show. */
  act: (action: string, args?: object) => Promise<void>;
  /** More about one item than `data` holds. */
  detail: <TDetail>(key: string) => Promise<TDetail>;
  /** The address of a file the plugin serves. */
  fileUrl: (key: string) => string;
}
