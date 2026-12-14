import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Item, List, Note, Panel } from "@spydersoft/homelens-sdk/ui";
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
    <Panel>
      {tasks.length === 0 && <Note>Nothing to do</Note>}
      <List>
        {tasks.map((task) => {
          const when = task.due ? due(task.due) : undefined;
          const checked = isDone(task);
          return (
            <Item
              key={task.id}
              lead={
                interactive ? (
                  <input
                    type="checkbox"
                    className="mt-1 h-8 w-8 shrink-0 accent-accent"
                    aria-label={task.title}
                    checked={checked}
                    onChange={() => void toggle(task)}
                  />
                ) : (
                  <span aria-hidden="true" className="mt-2 h-4 w-4 shrink-0 rounded border-2 border-muted" />
                )
              }
              title={<span className={checked ? "line-through opacity-50" : undefined}>{task.title}</span>}
              detail={
                <>
                  {when && <span className={when.late ? "text-warn" : undefined}>{when.text} · </span>}
                  {task.list}
                </>
              }
            />
          );
        })}
      </List>
      {message && <Note tone="warn">{message}</Note>}
    </Panel>
  );
}
