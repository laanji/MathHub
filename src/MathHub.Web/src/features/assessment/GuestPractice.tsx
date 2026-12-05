import { useState } from "react";
import { api } from "../../lib/api";
import { Messages, useResource } from "../workspace/Workspace";
type Q = { id: string; text: string; topic: string; options: string[] };
export function GuestPractice() {
  const r = useResource<Q[]>("/practice");
  const [index, setIndex] = useState(0);
  const [answers, setAnswers] = useState<Record<string, string>>({});
  const [result, setResult] = useState<number | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const q = r.data?.[index];
  return (
    <main className="portal narrow">
      <section className="panel">
        <span className="eyebrow">5 ЗАВДАНЬ · БЕЗ РЕЄСТРАЦІЇ</span>
        <h1>Спробуйте математику у своєму темпі</h1>
        <Messages error={error || r.error} />
        {result !== null ? (
          <>
            <h2>Правильних відповідей: {result}/5</h2>
            <p>
              Це коротке знайомство з платформою. Результат не зберігається та
              не визначає ваш рейтинг знань.
            </p>
            <a className="button primary" href="/register">
              Створити акаунт і пройти діагностику
            </a>
          </>
        ) : q ? (
          <>
            <p>
              Завдання {index + 1}/5 · {q.topic}
            </p>
            <h2>{q.text}</h2>
            <div className="answers">
              {q.options.map((o) => (
                <label key={o}>
                  <input
                    type="radio"
                    name="answer"
                    checked={answers[q.id] === o}
                    onChange={() => setAnswers({ ...answers, [q.id]: o })}
                  />
                  {o}
                </label>
              ))}
            </div>
            <button
              className="button primary"
              disabled={!answers[q.id] || busy}
              onClick={async () => {
                if (index < 4) {
                  setIndex(index + 1);
                  return;
                }
                setBusy(true);
                try {
                  const res = await api<{ correct: number }>(
                    "/practice",
                    "POST",
                    { answers },
                  );
                  setResult(res.correct);
                } catch (e) {
                  setError((e as Error).message);
                } finally {
                  setBusy(false);
                }
              }}
            >
              {index === 4 ? "Побачити результат" : "Наступне завдання"}
            </button>
          </>
        ) : (
          <p role="status">Завантажуємо завдання…</p>
        )}
      </section>
    </main>
  );
}
