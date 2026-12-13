import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { useState } from "react";
import "./styles.css";

interface Task {
  id: string;
  listId: string;
  list: string;
  title: string;
  due: string | null;
}

export interface TasksData {
  tasks: Task[];
  max: number;
}

type Props = Pick<WidgetProps<TasksData, { lists?: string[] }>, "data" | "settings" | "interactive" | "act">;

function due(date: string, now = new Date()) {
  const day = new Date(`${date}T00:00`);
  const days = Math.round((day.getTime() - new Date(now).setHours(0, 0, 0, 0)) / 86_400_000);
  if (days < 0) return { text: days === -1 ? "Yesterday" : `${-days} days ago`, late: true };
  if (days === 0) return { text: "Today", late: false };
  if (days === 1) return { text: "Tomorrow", late: false };
  return { text: day.toLocaleDateString(undefined, { weekday: "short", month: "short", day: "numeric" }), late: false };
}

export default function Widget({ data, settings, interactive, act }: Props) {
  // Checked off here, and kept in view so that it can be undone.
  const [done, setDone] = useState<Task[]>([]);
  const [message, setMessage] = useState<string>();
  if (!data) return null;

  const isDone = (task: Task) => done.some((d) => d.id === task.id);
  const wanted = (settings.lists ?? []).map((name) => name.trim().toLowerCase()).filter(Boolean);
  const open = data.tasks
    .filter((task) => !isDone(task) && (wanted.length === 0 || wanted.includes(task.list.toLowerCase())))
    .slice(0, data.max);
  const tasks = [...done, ...open];

  const toggle = async (task: Task) => {
    const undo = isDone(task);
    const change = (add: boolean) => setDone((list) => (add ? [...list, task] : list.filter((d) => d.id !== task.id)));
    change(!undo);
    setMessage(undefined);
    try {
      await act(undo ? "reopen" : "complete", { list: task.listId, task: task.id });
    } catch (error) {
      change(undo);
      setMessage((error as Error).message);
    }
  };

  return (
    <div>
      {tasks.length === 0 && <p className="text-2xl opacity-70">Nothing to do</p>}
      <ul className="space-y-3">
        {tasks.map((task) => {
          const when = task.due ? due(task.due) : undefined;
          const checked = isDone(task);
          return (
            <li key={task.id} className="flex items-start gap-4">
              {interactive ? (
                <input
                  type="checkbox"
                  className="mt-1 h-8 w-8 shrink-0"
                  aria-label={task.title}
                  checked={checked}
                  onChange={() => void toggle(task)}
                />
              ) : (
                <span aria-hidden="true" className="mt-2 h-4 w-4 shrink-0 rounded border-2 border-current opacity-60" />
              )}
              <div className="min-w-0">
                <p className={`text-2xl ${checked ? "line-through opacity-50" : ""}`}>{task.title}</p>
                <p className="text-lg opacity-60">
                  {when && <span className={when.late ? "text-amber-400" : undefined}>{when.text} · </span>}
                  {task.list}
                </p>
              </div>
            </li>
          );
        })}
      </ul>
      {message && <p className="text-lg text-amber-400">{message}</p>}
    </div>
  );
}
