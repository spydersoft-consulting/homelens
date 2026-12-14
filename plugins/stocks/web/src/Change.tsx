export function Change({ value, percent }: { value: number; percent: number | null }) {
  return (
    <span>
      <span aria-hidden="true" className={value < 0 ? "text-bad" : "text-good"}>
        {value < 0 ? "▼ " : "▲ "}
      </span>
      {value < 0 ? "−" : "+"}
      {percent === null ? Math.abs(value).toFixed(2) : `${Math.abs(percent).toFixed(1)}%`}
    </span>
  );
}
