import { useEffect, useState, type FormEvent } from "react";
import { api } from "../../lib/api";
import { levelLabel } from "../../lib/labels";
import type { Context, Question } from "../../lib/types";

const rankFor = (value: number) =>
  Math.round(value) < 15
    ? "Starter"
    : Math.round(value) < 35
      ? "Elementary"
      : Math.round(value) < 55
        ? "Intermediate"
        : Math.round(value) < 75
          ? "Advanced"
          : Math.round(value) < 90
            ? "Proficient"
            : "Master";

export function AdminBank() {
  const [questions, setQuestions] = useState<Question[]>([]);
  const [contexts, setContexts] = useState<Context[]>([]);
  const [filter, setFilter] = useState("starter");
  const [showArchived, setShowArchived] = useState(false);
  const [limit, setLimit] = useState(30);
  const [editing, setEditing] = useState<Question | null>(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  async function load() {
    const [q, c] = await Promise.all([
      api<Question[]>("/admin/questions"),
      api<Context[]>("/contexts"),
    ]);
    setQuestions(q);
    setContexts(c);
  }
  useEffect(() => {
    void load().catch((e: Error) => setError(e.message));
  }, []);
  async function save(body: object, id?: string) {
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await api(
        "/admin/questions" + (id ? "/" + id : ""),
        id ? "PUT" : "POST",
        body,
      );
      await load();
      setEditing(null);
      setNotice(
        "Збережено. Попередня версія залишається в історії вже розпочатих тестів.",
      );
    } catch (e) {
      setError((e as Error).message);
      throw e;
    } finally {
      setBusy(false);
    }
  }
  const visible = questions.filter(
    (q) => q.context === filter && (showArchived || q.active),
  );
  return (
    <main className="portal dashboard">
      <span className="eyebrow">БАНК ЗАВДАНЬ</span>
      <h1>Керування завданнями</h1>
      <p>
        Додавайте питання, числові відповіді та пояснення. Складність визначає
        ранг; діагностика добирає завдання в межах ±5 балів і охоплює ключові
        теми.
      </p>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {notice && (
        <p role="status" className="notice">
          {notice}
        </p>
      )}
      <div className="dashboard-grid">
        <section className="panel">
          <h2>{editing ? "Нова версія завдання" : "Додати завдання"}</h2>
          {contexts.length > 0 && (
            <BankEditor
              key={editing?.id ?? "new"}
              question={editing}
              contexts={contexts}
              initialContext={filter}
              busy={busy}
              onSave={save}
              onCancel={() => setEditing(null)}
            />
          )}
        </section>
        <section className="panel">
          <h2>Завдання в банку</h2>
          <label>
            Контекст
            <select
              value={filter}
              onChange={(e) => {
                setFilter(e.target.value);
                setLimit(30);
              }}
            >
              {contexts.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name}
                </option>
              ))}
            </select>
          </label>
          <label className="checkbox">
            <input
              type="checkbox"
              checked={showArchived}
              onChange={(e) => setShowArchived(e.target.checked)}
            />
            Показати архівні версії
          </label>
          <p>
            Активних:{" "}
            {questions.filter((q) => q.context === filter && q.active).length}.
            Показано {Math.min(limit, visible.length)} із {visible.length}.
          </p>
          <div className="topic-coverage" aria-label="Ключові теми контексту">
            {contexts
              .find((c) => c.id === filter)
              ?.topics?.map((topic) => (
                <span key={topic}>
                  {topic}:{" "}
                  {
                    questions.filter(
                      (q) =>
                        q.context === filter && q.topic === topic && q.active,
                    ).length
                  }
                </span>
              ))}
          </div>
          <div className="bank-list">
            {visible.slice(0, limit).map((q) => (
              <article key={q.id}>
                <p>
                  {q.topic} · {levelLabel(q.rank)} · складність{" "}
                  {q.difficulty.toFixed(1)} · версія {q.version}
                </p>
                <span className="badge">
                  {q.answerType === "Numeric"
                    ? "Числова відповідь"
                    : "Вибір відповіді"}
                  {q.active ? "" : " · Архів"}
                </span>
                <h3>{q.text}</h3>
                <p>Правильна відповідь: {q.correctAnswer}</p>
                {q.explanation && (
                  <details>
                    <summary>Пояснення</summary>
                    <p>{q.explanation}</p>
                  </details>
                )}
                <div className="page-actions">
                  <button
                    className="button secondary"
                    disabled={busy}
                    onClick={() => {
                      setEditing(q);
                      window.scrollTo({ top: 0, behavior: "smooth" });
                    }}
                  >
                    Редагувати
                  </button>
                  {q.active && (
                    <button
                      className="button secondary"
                      disabled={busy}
                      onClick={() =>
                        void save(
                          {
                            context: q.context,
                            text: q.text,
                            topic: q.topic,
                            options: JSON.parse(q.optionsJson),
                            correctAnswer: q.correctAnswer,
                            difficulty: q.difficulty,
                            rank: q.rank,
                            answerType: q.answerType,
                            numericTolerance: q.numericTolerance,
                            explanation: q.explanation,
                            active: false,
                          },
                          q.id,
                        ).catch(() => {})
                      }
                    >
                      Архівувати
                    </button>
                  )}
                </div>
              </article>
            ))}
          </div>
          {visible.length > limit && (
            <button
              className="button secondary"
              onClick={() => setLimit(limit + 30)}
            >
              Показати ще 30
            </button>
          )}
        </section>
      </div>
    </main>
  );
}

function BankEditor({
  question,
  contexts,
  initialContext,
  busy,
  onSave,
  onCancel,
}: {
  question: Question | null;
  contexts: Context[];
  initialContext: string;
  busy: boolean;
  onSave: (body: object, id?: string) => Promise<void>;
  onCancel: () => void;
}) {
  const [type, setType] = useState<string>(
    question?.answerType ?? "SingleChoice",
  );
  const [difficulty, setDifficulty] = useState(
    String(question?.difficulty ?? ""),
  );
  const [context, setContext] = useState(question?.context ?? initialContext);
  const [active, setActive] = useState(question?.active ?? true);
  async function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const form = e.currentTarget;
    const data = new FormData(form);
    try {
      await onSave(
        {
          context,
          text: data.get("text"),
          topic: data.get("topic"),
          explanation: data.get("explanation"),
          options:
            type === "Numeric"
              ? []
              : [0, 1, 2, 3].map((i) => data.get("option" + i)),
          correctAnswer: data.get("correctAnswer"),
          difficulty: Number(difficulty),
          rank: rankFor(Number(difficulty)),
          answerType: type,
          numericTolerance:
            type === "Numeric" ? Number(data.get("tolerance")) : 0,
          active,
        },
        question?.id,
      );
      if (!question) {
        form.reset();
        setDifficulty("");
        setType("SingleChoice");
      }
    } catch {
      /* The parent displays the server validation message. */
    }
  }
  return (
    <form onSubmit={submit}>
      <label>
        Контекст
        <select value={context} onChange={(e) => setContext(e.target.value)}>
          {contexts.map((c) => (
            <option value={c.id} key={c.id}>
              {c.name}
            </option>
          ))}
        </select>
      </label>
      <label>
        Тема
        <input
          name="topic"
          required
          maxLength={100}
          list="curriculum-topics"
          defaultValue={question?.topic}
        />
      </label>
      <datalist id="curriculum-topics">
        {contexts
          .find((c) => c.id === context)
          ?.topics?.map((t) => <option value={t} key={t} />)}
      </datalist>
      <label>
        Текст завдання
        <textarea
          name="text"
          required
          maxLength={2000}
          defaultValue={question?.text}
        />
      </label>
      <label>
        Тип відповіді
        <select value={type} onChange={(e) => setType(e.target.value)}>
          <option value="SingleChoice">Вибір із чотирьох варіантів</option>
          <option value="Numeric">Числова відповідь</option>
        </select>
      </label>
      {type === "SingleChoice" &&
        [0, 1, 2, 3].map((i) => (
          <label key={i}>
            Варіант {i + 1}
            <input
              name={"option" + i}
              required
              maxLength={200}
              defaultValue={
                question ? (JSON.parse(question.optionsJson)[i] ?? "") : ""
              }
            />
          </label>
        ))}
      <label>
        {type === "Numeric"
          ? "Правильна числова відповідь"
          : "Правильна відповідь — точно як один із варіантів"}
        <input
          name="correctAnswer"
          required
          maxLength={200}
          defaultValue={question?.correctAnswer}
        />
      </label>
      {type === "Numeric" && (
        <label>
          Допустима абсолютна похибка
          <input
            type="number"
            name="tolerance"
            required
            min="0"
            max="1"
            step="0.000001"
            defaultValue={question?.numericTolerance ?? 0}
          />
        </label>
      )}
      <label>
        Складність від 0 до 100
        <input
          type="number"
          required
          min="0"
          max="100"
          step="0.1"
          value={difficulty}
          onChange={(e) => setDifficulty(e.target.value)}
        />
      </label>
      <label>
        Ранг
        <input
          readOnly
          value={
            difficulty === ""
              ? "Спочатку вкажіть складність"
              : levelLabel(rankFor(Number(difficulty)))
          }
        />
      </label>
      <p>Ранг автоматично відповідає складності завдання за шкалою рейтингу.</p>
      <label>
        Пояснення розв’язку
        <textarea
          name="explanation"
          required={active}
          maxLength={4000}
          defaultValue={question?.explanation}
        />
      </label>
      <label className="checkbox">
        <input
          type="checkbox"
          checked={active}
          onChange={(e) => setActive(e.target.checked)}
        />
        Активне завдання
      </label>
      <div className="page-actions">
        <button className="button primary" disabled={busy}>
          {busy ? "Зберігаємо…" : "Зберегти завдання"}
        </button>
        {question && (
          <button type="button" className="button secondary" onClick={onCancel}>
            Скасувати
          </button>
        )}
      </div>
    </form>
  );
}
