import { useCallback, useEffect, useState } from "react";
import { api } from "../../lib/api";
import type { Account } from "../../lib/types";

type Daily = {
  day: string;
  question: string;
  options: number[];
  completed: boolean;
  correct: boolean | null;
  streak: number;
};
type Props = {
  account?: Account | null;
  ready?: boolean;
  mode?: "home" | "progress";
  onStreakChange?: (streak: number) => void;
};
const kyivDay = () =>
  new Intl.DateTimeFormat("en-CA", { timeZone: "Europe/Kyiv" }).format(
    new Date(),
  );

export function DailyTask({
  account,
  ready = true,
  mode = "home",
  onStreakChange,
}: Props) {
  const allowed = mode === "progress" || account?.role === "Student";
  const [data, setData] = useState<Daily | null>(null);
  const [selected, setSelected] = useState<number | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);
  const load = useCallback(async (signal?: AbortSignal) => {
    setError("");
    setLoading(true);
    try {
      const next = await api<Daily>("/portal/daily");
      if (!signal?.aborted) {
        setData(next);
        setSelected(null);
      }
    } catch (e) {
      if (!signal?.aborted) setError((e as Error).message);
    } finally {
      if (!signal?.aborted) setLoading(false);
    }
  }, []);
  useEffect(() => {
    if (!allowed || !ready) return;
    const controller = new AbortController();
    void load(controller.signal);
    let day = kyivDay();
    const refresh = () => {
      const today = kyivDay();
      if (today !== day) {
        day = today;
        void load(controller.signal);
      }
    };
    const timer = window.setInterval(refresh, 60_000);
    window.addEventListener("focus", refresh);
    return () => {
      controller.abort();
      clearInterval(timer);
      window.removeEventListener("focus", refresh);
    };
  }, [allowed, ready, account?.id, load]);
  useEffect(() => {
    if (data) onStreakChange?.(data.streak);
  }, [data, onStreakChange]);
  async function answer() {
    if (selected === null || busy || data?.completed) return;
    setBusy(true);
    setError("");
    try {
      setData(await api<Daily>("/portal/daily", "POST", { answer: selected }));
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <section
      className={
        "daily-task " + (mode === "home" ? "daily-task-home" : "panel")
      }
      aria-labelledby={"daily-title-" + mode}
    >
      <div className="daily-topline">
        <span>1 завдання на день</span>
        {data && <span className="daily-streak">Серія: {data.streak} дн.</span>}
      </div>
      <h2 id={"daily-title-" + mode}>Щоденний тест</h2>
      <p className="daily-intro">
        Новий день — нова задача. Розв’язуйте й збирайте серію активних днів.
      </p>
      {!ready || (allowed && loading && !data) ? (
        <p role="status">Завантажуємо завдання…</p>
      ) : !allowed ? (
        <div className="daily-invitation">
          <p>
            {account
              ? "Щоденний тест доступний в учнівському акаунті. Перейдіть у свій простір, щоб продовжити роботу."
              : "Увійдіть, щоб отримати сьогоднішню задачу та зберегти результат у своєму акаунті."}
          </p>
          <div className="daily-invitation-actions">
            <a
              className="button primary"
              href={account ? "/account" : "/login"}
            >
              {account ? "Відкрити мій простір" : "Увійти та пройти тест"}
            </a>
            {!account && (
              <a className="button secondary daily-secondary" href="/practice">
                Спробувати практику без реєстрації
              </a>
            )}
          </div>
        </div>
      ) : data ? (
        <>
          <div className="daily-question">
            <span>
              Завдання на{" "}
              {new Date(data.day + "T12:00:00Z").toLocaleDateString("uk-UA", {
                day: "numeric",
                month: "long",
                timeZone: "Europe/Kyiv",
              })}
            </span>
            <h3>{data.question}</h3>
          </div>
          {data.completed ? (
            <div
              className={
                "daily-result " + (data.correct ? "is-correct" : "is-incorrect")
              }
              role="status"
            >
              <strong>
                {data.correct
                  ? "Правильно! Завдання виконано."
                  : "Відповідь не зовсім правильна."}
              </strong>
              <p>Вашу спробу збережено. Наступне завдання буде завтра.</p>
              {mode === "home" && (
                <a href="/progress">Переглянути мій прогрес</a>
              )}
            </div>
          ) : (
            <form
              onSubmit={(e) => {
                e.preventDefault();
                void answer();
              }}
            >
              <fieldset disabled={busy || loading} className="daily-options">
                <legend>Оберіть одну відповідь</legend>
                {data.options.map((n) => (
                  <label
                    key={n}
                    className={selected === n ? "is-selected" : ""}
                  >
                    <input
                      type="radio"
                      name={"daily-answer-" + mode}
                      value={n}
                      checked={selected === n}
                      onChange={() => setSelected(n)}
                      required
                    />
                    <span>{n}</span>
                  </label>
                ))}
              </fieldset>
              <button
                className="button primary daily-submit"
                disabled={selected === null || busy || loading}
              >
                {busy ? "Зберігаємо…" : "Перевірити відповідь"}
              </button>
            </form>
          )}
        </>
      ) : null}
      {error && (
        <div className="daily-error" role="alert">
          <p>{error}</p>
          <button
            className="button secondary"
            onClick={() => void load()}
            disabled={busy || loading}
          >
            Оновити завдання
          </button>
        </div>
      )}
      <p className="daily-footnote">
        Тримайте темп навчання з щоденним завданням.
      </p>
    </section>
  );
}
