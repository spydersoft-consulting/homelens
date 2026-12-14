import type { ReactNode } from "react";

/* Building blocks for widgets. The shell draws the card around each one. */

export type Tone = "muted" | "good" | "warn" | "bad" | "info";

const text: Record<Tone, string> = {
  muted: "text-muted",
  good: "text-good",
  warn: "text-warn",
  bad: "text-bad",
  info: "text-info",
};

const fill: Record<Tone, string> = {
  muted: "bg-muted",
  good: "bg-good",
  warn: "bg-warn",
  bad: "bg-bad",
  info: "bg-info",
};

/** A widget's outer box. The shell leaves no space round a widget, so each makes its own. */
export function Panel({ className = "", children }: { className?: string; children: ReactNode }) {
  return <div className={`min-h-full p-6 ${className}`}>{children}</div>;
}

/** Something said in place of content, or beside it: loading, empty, or a problem. */
export function Note({ tone = "muted", children }: { tone?: Tone; children: ReactNode }) {
  return <p className={`${tone === "muted" ? "text-2xl" : "text-lg"} ${text[tone]}`}>{children}</p>;
}

/** A status light. */
export function Dot({ tone, className = "" }: { tone: Tone; className?: string }) {
  return <span className={`h-4 w-4 shrink-0 rounded-full ${fill[tone]} ${className}`} />;
}

/** One figure, read from across the room. */
export function Stat({ label, value, detail }: { label?: ReactNode; value: ReactNode; detail?: ReactNode }) {
  return (
    <div>
      {label && <p className="text-2xl text-muted">{label}</p>}
      <p className="text-8xl font-light tabular-nums">{value}</p>
      {detail && <p className="text-3xl text-muted">{detail}</p>}
    </div>
  );
}

export function List({ children, className = "space-y-3" }: { children: ReactNode; className?: string }) {
  return <ul className={className}>{children}</ul>;
}

interface ItemProps {
  lead?: ReactNode;
  title: ReactNode;
  detail?: ReactNode;
  end?: ReactNode;
  size?: "small" | "medium" | "large";
  /** Makes the row a button. Leave it out when the widget is not interactive. */
  onPress?: () => void;
  pressed?: boolean;
  expanded?: boolean;
  /** Draws the row as something to press. */
  boxed?: boolean;
}

const sizes = {
  small: ["text-xl", "text-base"],
  medium: ["text-2xl", "text-lg"],
  large: ["text-3xl", "text-xl"],
};

export function Item({ lead, title, detail, end, size = "medium", onPress, pressed, expanded, boxed }: ItemProps) {
  const [titleSize, detailSize] = sizes[size];
  const content = (
    <>
      {lead}
      <span className="min-w-0 flex-1">
        <span className={`block ${titleSize}`}>{title}</span>
        {detail && <span className={`block text-muted ${detailSize}`}>{detail}</span>}
      </span>
      {end && <span className={`shrink-0 ${titleSize}`}>{end}</span>}
    </>
  );
  const row = `flex w-full items-start gap-3 text-left ${boxed ? "rounded-lg bg-raised px-3 py-2" : ""}`;

  return (
    <li>
      {onPress ? (
        <button className={row} aria-pressed={pressed} aria-expanded={expanded} onClick={onPress}>
          {content}
        </button>
      ) : (
        <div className={row}>{content}</div>
      )}
    </li>
  );
}

/** One of a few choices. */
export function Chip({ pressed, onPress, children }: { pressed: boolean; onPress: () => void; children: ReactNode }) {
  return (
    <button
      className={`rounded-lg px-4 py-2 ${pressed ? "bg-raised ring-2 ring-accent" : "bg-raised text-muted"}`}
      aria-pressed={pressed}
      onClick={onPress}
    >
      {children}
    </button>
  );
}
