import { useEffect, useState, type FormEvent } from "react";
import { api } from "../../lib/api";
type Cohort = { name: string; minAge: number; maxAge: number };
type Policy = { version: number; cohorts: Cohort[] };
export function CohortSettings() {
  const [policy, setPolicy] = useState<Policy | null>(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  async function load() {
    setPolicy(await api<Policy>("/management/age-cohorts"));
  }
  useEffect(() => {
    void load().catch((e: Error) => setError(e.message));
  }, []);
  function change(index: number, field: keyof Cohort, value: string) {
    setPolicy((p) =>
      p
        ? {
            ...p,
            cohorts: p.cohorts.map((c, i) =>
              i === index
                ? { ...c, [field]: field === "name" ? value : Number(value) }
                : c,
            ),
          }
        : p,
    );
  }
  async function save(e: FormEvent) {
    e.preventDefault();
    if (!policy) return;
    setBusy(true);
    setError("");
    setNotice("");
    try {
      setPolicy(await api<Policy>("/management/age-cohorts", "PUT", policy));
      setNotice(
        "Когорти збережено. Нові межі застосовуються до нових записів; склад чинних груп збережено.",
      );
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <section className="panel cohort-settings">
      <h2>Вікові когорти</h2>
      <p>
        Учні однієї групи належать до однієї когорти. Укажіть неперервні вікові
        діапазони від 5 до 100 років без перетинів.
      </p>
      <p>
        Зміна меж не переносить учнів із чинних груп автоматично. Нові записи
        використовують нові налаштування.
      </p>
      {error && (
        <p role="alert" className="error">
          {error}{" "}
          <button
            type="button"
            onClick={() => void load().catch((e: Error) => setError(e.message))}
          >
            Оновити дані
          </button>
        </p>
      )}
      {notice && (
        <p role="status" className="notice">
          {notice}
        </p>
      )}
      {policy ? (
        <form onSubmit={save}>
          <div className="cohort-rows">
            {policy.cohorts.map((c, i) => (
              <fieldset key={i} disabled={busy} className="cohort-row">
                <legend>Когорта {i + 1}</legend>
                <label>
                  Назва
                  <input
                    required
                    maxLength={40}
                    value={c.name}
                    onChange={(e) => change(i, "name", e.target.value)}
                  />
                </label>
                <label>
                  Вік від
                  <input
                    required
                    type="number"
                    min="5"
                    max="100"
                    step="1"
                    value={c.minAge}
                    onChange={(e) => change(i, "minAge", e.target.value)}
                  />
                </label>
                <label>
                  Вік до
                  <input
                    required
                    type="number"
                    min="5"
                    max="100"
                    step="1"
                    value={c.maxAge}
                    onChange={(e) => change(i, "maxAge", e.target.value)}
                  />
                </label>
                <button
                  type="button"
                  className="button secondary"
                  disabled={policy.cohorts.length === 1}
                  onClick={() =>
                    setPolicy({
                      ...policy,
                      cohorts: policy.cohorts.filter((_, n) => n !== i),
                    })
                  }
                >
                  Прибрати
                </button>
              </fieldset>
            ))}
          </div>
          <div className="page-actions">
            <button
              type="button"
              className="button secondary"
              disabled={busy || policy.cohorts.length >= 20}
              onClick={() =>
                setPolicy({
                  ...policy,
                  cohorts: [
                    ...policy.cohorts,
                    { name: "Нова когорта", minAge: 100, maxAge: 100 },
                  ],
                })
              }
            >
              Додати когорту
            </button>
            <button className="button primary" disabled={busy}>
              {busy ? "Зберігаємо…" : "Зберегти когорти"}
            </button>
          </div>
        </form>
      ) : (
        <p role="status">Завантажуємо налаштування…</p>
      )}
    </section>
  );
}
