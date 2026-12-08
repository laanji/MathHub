import { useRef, useState } from "react";
import { api } from "../../lib/api";
import { Form, Field, Messages, type Lesson } from "./Workspace";
export function IndividualControls({
  lesson,
  student,
  onChanged,
}: {
  lesson: Lesson;
  student: string;
  onChanged: () => Promise<void>;
}) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const request = useRef<{ payload: string; id: string } | null>(null);
  async function change(next: string | null) {
    const payload = next ?? "cancel";
    if (request.current?.payload !== payload)
      request.current = { payload, id: crypto.randomUUID() };
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(`/school/lessons/${lesson.id}/change`, "POST", {
        studentId: student,
        requestId: request.current.id,
        newStartsAt: next ? new Date(next).toISOString() : null,
      });
      await onChanged();
      setNotice(next ? "Заняття перенесено." : "Заняття скасовано.");
      request.current = null;
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  const free = new Date(lesson.startsAt).getTime() - Date.now() >= 12 * 3600000;
  return (
    <details className="individual-controls">
      <summary>Перенести або скасувати заняття</summary>
      <p>
        {free
          ? "Зараз можна змінити заняття без оплати — до початку щонайменше 12 годин."
          : "До початку менше 12 годин. При скасуванні чи перенесенні буде списана повна вартість заняття."}
      </p>
      <Messages error={error} notice={notice} />
      <Form
        busy={busy}
        label="Перенести на обраний час"
        onSubmit={(f) => void change(String(f.get("startsAt")))}
      >
        <Field
          label="Новий початок (місцевий час комп’ютера)"
          name="startsAt"
          type="datetime-local"
        />
      </Form>
      <button
        className="button secondary"
        disabled={busy}
        onClick={() => void change(null)}
      >
        {free
          ? "Підтвердити скасування без оплати"
          : "Підтвердити скасування з оплатою"}
      </button>
      {!free && (
        <p>
          Для підтвердженого винятку зверніться до{" "}
          <a href="/support">підтримки</a>.
        </p>
      )}
    </details>
  );
}
