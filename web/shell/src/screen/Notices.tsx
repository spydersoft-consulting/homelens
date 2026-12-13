import { API, send } from "../api";
import { useNow } from "../layout/pages";
import type { Notice } from "./useScreenState";

const CAMERA_MS = 2_000;

function remaining(endsAt: string, now: Date) {
  const seconds = Math.max(0, Math.ceil((Date.parse(endsAt) - now.getTime()) / 1000));
  const hours = Math.floor(seconds / 3600);
  const minutes = String(Math.floor(seconds / 60) % 60).padStart(hours ? 2 : 1, "0");
  return `${hours ? `${hours}:` : ""}${minutes}:${String(seconds % 60).padStart(2, "0")}`;
}

/** The most pressing notice, over everything else. */
export function Notices({ notices, interactive }: { notices: Notice[]; interactive: boolean }) {
  const now = useNow(notices.length ? 500 : 60_000);
  const live = notices.filter((notice) => Date.parse(notice.expiresAt) > now.getTime());
  // The newest alert, else the newest of anything.
  const notice = [...live].reverse().find((n) => n.level === "alert") ?? live[live.length - 1];
  if (!notice) return null;

  return (
    <div
      role="alertdialog"
      aria-label={notice.title}
      className={`fixed inset-0 z-40 flex flex-col items-center justify-center gap-6 p-10 text-center ${notice.level === "alert" ? "bg-red-950" : "bg-slate-950"}`}
    >
      <h2 className="text-7xl font-light">{notice.title}</h2>
      {notice.message && <p className="max-w-5xl text-3xl opacity-80">{notice.message}</p>}
      {notice.endsAt && (
        <p className="text-[12rem] leading-none font-light tabular-nums">{remaining(notice.endsAt, now)}</p>
      )}
      {notice.camera && (
        <img
          className="min-h-0 max-w-full flex-1 object-contain"
          alt={notice.title}
          src={`${API}/notices/${notice.id}/image?t=${Math.floor(now.getTime() / CAMERA_MS)}`}
        />
      )}
      {live.length > 1 && <p className="text-xl opacity-60">and {live.length - 1} more</p>}
      {interactive && (
        <button className="button text-2xl" onClick={() => void send("DELETE", `/notices/${notice.id}`)}>
          Dismiss
        </button>
      )}
    </div>
  );
}
