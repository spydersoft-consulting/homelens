import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { useEffect, useState } from "react";
import "./styles.css";

const frames = {
  thin: "border-2 border-slate-100 shadow-2xl",
  wide: "border-8 border-slate-100 shadow-2xl",
  none: "",
};

export interface PhotosData {
  photos: { key: string; takenAt: string | null }[];
  seconds: number;
  fit: "contain" | "cover";
  showDate?: boolean;
  frame?: keyof typeof frames;
}

type Props = Pick<WidgetProps<PhotosData>, "data" | "animation" | "interactive" | "fileUrl">;

/** A photo frame: one photograph at a time, the next loaded before it is shown. */
export default function Widget({ data, animation, interactive, fileUrl }: Props) {
  const [index, setIndex] = useState(0);
  const [shown, setShown] = useState<{ url: string; takenAt: string | null }>();
  const count = data?.photos.length ?? 0;
  const photo = count ? data!.photos[index % count] : undefined;
  const url = photo && fileUrl(photo.key);
  const seconds = data?.seconds ?? 60;

  useEffect(() => {
    if (!url) return;
    const image = new Image();
    const next = () => setIndex((i) => i + 1);
    let timer: ReturnType<typeof setTimeout>;
    image.onload = () => {
      setShown({ url, takenAt: photo!.takenAt });
      timer = setTimeout(next, seconds * 1000);
    };
    image.onerror = () => {
      timer = setTimeout(next, 5000);
    };
    image.src = url;
    return () => {
      image.onload = image.onerror = null;
      clearTimeout(timer);
    };
    // The address and the duration identify what to show; the rest follows from them.
  }, [url, seconds, index]); // eslint-disable-line react-hooks/exhaustive-deps

  if (!shown) return null;

  const frame = `absolute inset-0 m-auto rounded ${frames[data!.frame ?? "thin"]} ${
    data!.fit === "cover" ? "h-full w-full object-cover" : "max-h-full max-w-full"
  } ${animation === "none" ? "" : "starting:opacity-0 transition-opacity duration-1000"}`;

  return (
    <figure className="flex h-full min-h-60 flex-col gap-1 p-1">
      <div className="relative min-h-0 flex-1">
        <img
          key={shown.url}
          src={shown.url}
          alt=""
          className={frame}
          onClick={interactive ? () => setIndex((i) => i + 1) : undefined}
        />
      </div>
      {data!.showDate && shown.takenAt && (
        <figcaption className="text-center text-lg text-muted">
          {new Date(shown.takenAt).toLocaleDateString(undefined, { month: "long", year: "numeric" })}
        </figcaption>
      )}
    </figure>
  );
}
