import { useState } from "react";
import { api, download } from "../../lib/api";
import { navigate } from "../../lib/router";
import { levelLabel } from "../../lib/labels";
import { date, Form, Field, Messages, useResource } from "./Workspace";

type Module = {
  id: string;
  title: string;
  groupId: string;
  courseId: string;
  courseTitle: string;
  slotsJson: string;
  status: string;
  endsAt: string;
  initialScore: number;
  test: { id: string; status: string; score: number | null } | null;
};
type Certificate = {
  id: string;
  code: string;
  moduleTitle: string;
  initialScore: number;
  finalScore: number;
  issuedAt: string;
};
type Overview = {
  tests: {
    id: string;
    kind: string;
    score: number;
    completedAt: string;
    baselineScore: number | null;
  }[];
  challenges: string[];
  modules: Module[];
  certificates: Certificate[];
  enrollments: { id: string; courseId: string; groupId: string }[];
};
type Boards = {
  canEditLeague: boolean;
  profile: { alias: string; optIn: boolean } | null;
  score: number | null;
  nextScore: number | null;
  subrankPercent: number | null;
  rank: string | null;
  cohort: string | null;
  entries: { position: number; alias: string; score: number; isMe: boolean }[];
  groups: {
    id: string;
    slot: string;
    entries: {
      position: number;
      alias: string;
      streak: number;
      isMe: boolean;
    }[];
  }[];
};
type ReviewOption = {
  id: string;
  displayName: string;
  visits: number;
  canReview: boolean;
  review: { rating: number; text: string; hidden: boolean } | null;
};

export function SchoolProgress({
  student,
  readOnly,
}: {
  student: string;
  readOnly: boolean;
}) {
  const base = `/school/students/${student}`;
  const overview = useResource<Overview>(base + "/overview");
  const boards = useResource<Boards>(base + "/boards");
  const reviews = useResource<ReviewOption[]>(base + "/reviews");
  const targets = useResource<
    {
      id: string;
      courseId: string;
      slot: string;
      ageCohort: string;
      activeCount: number;
    }[]
  >(base + "/groups");
  const [tab, setTab] = useState("tests");
  async function start(path: string) {
    await api(path, "POST");
    navigate("/account");
  }
  return (
    <section className="school-progress">
      <div className="school-tabs" aria-label="Результати та спільнота">
        {[
          ["tests", "Тести й сертифікати"],
          ["boards", "Ліги та серія"],
          ["reviews", "Відгуки"],
        ].map(([id, title]) => (
          <button
            type="button"
            key={id}
            className={tab === id ? "active" : ""}
            aria-pressed={tab === id}
            onClick={() => setTab(id)}
          >
            {title}
          </button>
        ))}
      </div>
      <Messages
        error={overview.error || boards.error || reviews.error || targets.error}
        notice={overview.notice || boards.notice || reviews.notice}
      />
      {tab === "tests" && overview.data && (
        <>
          {overview.data.challenges.map((id) => (
            <article className="panel challenge-card" key={id}>
              <h3>Готові до складніших задач?</h3>
              <p>
                Ви правильно розв’язали щонайменше 90% задач свого рангу.
                Спробуйте 5 задач наступного рівня.
              </p>
              {readOnly ? (
                <p>Додатковий тест проходить учень у своєму акаунті.</p>
              ) : (
                <button
                  className="button primary"
                  disabled={overview.busy}
                  onClick={() =>
                    void overview.run(() =>
                      start(`/school/tests/${id}/challenge`),
                    )
                  }
                >
                  Пройти додатковий тест
                </button>
              )}
            </article>
          ))}
          <h3>Навчальні модулі</h3>
          {!overview.data.modules.length && (
            <p>
              Коли викладач відкриє модуль вашої групи, він з’явиться тут разом
              із терміном завершення.
            </p>
          )}
          <div className="school-card-grid">
            {overview.data.modules.map((m) => (
              <article className="panel" key={m.id}>
                <h4>{m.title}</h4>
                <p>{m.courseTitle}</p>
                <p>
                  {m.status === "Closed"
                    ? "Модуль завершено"
                    : `Навчання до ${date(m.endsAt)}`}
                </p>
                {m.test?.status === "Completed" ? (
                  <>
                    <p>
                      Результат:{" "}
                      <strong>
                        {m.initialScore} → {m.test.score}
                      </strong>
                    </p>
                    <details>
                      <summary>Наступна навчальна група</summary>
                      <p>
                        Можна продовжити з поточною групою або перейти в іншу
                        групу цього курсу за новим рейтингом.
                      </p>
                      <button
                        className="button secondary"
                        disabled={overview.busy}
                        onClick={() =>
                          void overview.run(
                            () =>
                              api(`/school/modules/${m.id}/stay`, "POST", {
                                studentId: student,
                              }),
                            "Ви продовжуєте навчання в поточній групі.",
                          )
                        }
                      >
                        Залишитися в групі
                      </button>
                      <Form
                        busy={overview.busy}
                        label="Підібрати групу за новим рейтингом"
                        onSubmit={(f) =>
                          void overview.run(() =>
                            api(`/school/modules/${m.id}/regroup`, "POST", {
                              studentId: student,
                              slot: f.get("slot"),
                            }),
                          )
                        }
                      >
                        <label>
                          Зручний розклад
                          <select name="slot" required>
                            {(JSON.parse(m.slotsJson) as string[]).map(
                              (slot) => (
                                <option value={slot} key={slot}>
                                  {slot}
                                </option>
                              ),
                            )}
                          </select>
                        </label>
                      </Form>
                      <Form
                        busy={overview.busy}
                        label="Перейти в обрану групу"
                        onSubmit={(f) =>
                          void overview.run(() =>
                            api("/school/groups/transfer", "POST", {
                              enrollmentId: overview.data?.enrollments.find(
                                (e) => e.courseId === m.courseId,
                              )?.id,
                              targetGroupId: f.get("group"),
                            }),
                          )
                        }
                      >
                        <label>
                          Група
                          <select name="group" required>
                            <option value="">Оберіть інший розклад</option>
                            {targets.data
                              ?.filter(
                                (g) =>
                                  g.courseId === m.courseId &&
                                  g.id !==
                                    overview.data?.enrollments.find(
                                      (e) => e.courseId === m.courseId,
                                    )?.groupId,
                              )
                              .map((g) => (
                                <option value={g.id} key={g.id}>
                                  {g.slot} · {g.ageCohort} · {g.activeCount}{" "}
                                  учнів
                                </option>
                              ))}
                          </select>
                        </label>
                      </Form>
                    </details>
                  </>
                ) : m.status === "Closed" && !readOnly ? (
                  <button
                    className="button primary"
                    disabled={overview.busy}
                    onClick={() =>
                      void overview.run(() =>
                        start(`/school/modules/${m.id}/exit`),
                      )
                    }
                  >
                    {m.test
                      ? "Продовжити підсумковий тест"
                      : "Пройти підсумковий тест"}
                  </button>
                ) : m.status === "Closed" ? (
                  <p>Підсумковий тест доступний в акаунті учня.</p>
                ) : null}
              </article>
            ))}
          </div>
          <h3>Сертифікати</h3>
          {!overview.data.certificates.length && (
            <p>
              Після підсумкового тесту тут з’явиться PDF із результатом і кодом
              перевірки.
            </p>
          )}
          {overview.data.certificates.map((c) => (
            <article className="panel certificate-card" key={c.id}>
              <div>
                <h4>{c.moduleTitle}</h4>
                <p>
                  {c.initialScore} → {c.finalScore} балів · {date(c.issuedAt)}
                </p>
              </div>
              <div className="page-actions">
                <button
                  className="button primary"
                  disabled={overview.busy}
                  onClick={() =>
                    void overview.run(
                      () => download(`/school/certificates/${c.id}/pdf`),
                      "Сертифікат завантажено.",
                    )
                  }
                >
                  Завантажити PDF
                </button>
                <a
                  className="button secondary"
                  href={`/certificate?code=${c.code}`}
                >
                  Перевірити сертифікат
                </a>
              </div>
            </article>
          ))}
          <details className="panel">
            <summary>Історія тестів і приросту</summary>
            {overview.data.tests.map((t) => (
              <p key={t.id}>
                {t.kind === "Exit"
                  ? "Підсумковий тест"
                  : t.kind === "LevelUp"
                    ? "Додатковий тест"
                    : "Вхідна діагностика"}{" "}
                · {date(t.completedAt)} — <strong>{t.score}/100</strong>
                {t.baselineScore !== null &&
                  ` (${t.score - t.baselineScore >= 0 ? "+" : ""}${t.score - t.baselineScore})`}
              </p>
            ))}
          </details>
        </>
      )}
      {tab === "boards" && boards.data && (
        <>
          {boards.data.score !== null && (
            <article className="panel subrank-card">
              <h3>
                {levelLabel(boards.data.rank ?? "")}: {boards.data.score}/100
              </h3>
              <p>
                {boards.data.score === 100
                  ? "Найвищий результат шкали"
                  : boards.data.nextScore === 100
                    ? "До верхньої межі шкали — 100 балів"
                    : `Наступний підрівень — від ${boards.data.nextScore} балів`}
              </p>
              <progress
                value={boards.data.subrankPercent ?? 0}
                max={100}
                aria-label="Прогрес до наступного підрівня"
              />
            </article>
          )}
          <details className="panel" open={!boards.data.profile?.optIn}>
            <summary>Моя участь у лізі</summary>
            <p>
              У таблиці видно лише псевдонім і рейтинг. Для дитини до 16 років
              згоду надають батьки.
            </p>
            {boards.data.canEditLeague ? (
              <Form
                key={student + (boards.data.profile?.alias ?? "")}
                busy={boards.busy}
                onSubmit={(f) =>
                  void boards.run(() =>
                    api(base + "/league", "PUT", {
                      alias: f.get("alias"),
                      optIn: f.get("optIn") === "on",
                    }),
                  )
                }
              >
                <Field
                  label="Псевдонім (до 40 символів)"
                  name="alias"
                  value={boards.data.profile?.alias ?? ""}
                />
                <label className="check-label">
                  <input
                    type="checkbox"
                    name="optIn"
                    defaultChecked={boards.data.profile?.optIn ?? false}
                  />
                  Брати участь у лізі
                  {readOnly ? " — надаю згоду для дитини" : ""}
                </label>
              </Form>
            ) : (
              <p>Попросіть батьків налаштувати вашу участь у своєму акаунті.</p>
            )}
          </details>
          <h3>
            Ліга {levelLabel(boards.data.rank ?? "")} ·{" "}
            {boards.data.cohort ?? "рівень ще не визначено"}
          </h3>
          {boards.data.entries.length ? (
            <div className="table-scroll">
              <table>
                <thead>
                  <tr>
                    <th>Місце</th>
                    <th>Учень</th>
                    <th>Рейтинг</th>
                  </tr>
                </thead>
                <tbody>
                  {boards.data.entries.map((e) => (
                    <tr key={e.position} className={e.isMe ? "is-me" : ""}>
                      <td>{e.position}</td>
                      <td>
                        {e.alias}
                        {e.isMe && " (ви)"}
                      </td>
                      <td>{e.score}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            <p>У цій лізі поки немає учасників.</p>
          )}
          <h3>Серії активності у ваших групах</h3>
          {boards.data.groups.map((g) => (
            <article className="panel" key={g.id}>
              <h4>{g.slot}</h4>
              <ol className="streak-board">
                {g.entries.map((e) => (
                  <li key={e.position} className={e.isMe ? "is-me" : ""}>
                    <span>
                      {e.alias}
                      {e.isMe && " (ви)"}
                    </span>
                    <strong>{e.streak} дн.</strong>
                  </li>
                ))}
              </ol>
            </article>
          ))}
        </>
      )}
      {tab === "reviews" && (
        <>
          {!reviews.data?.length && (
            <p>
              Після першого відвіданого заняття тут з’явиться викладач, а після
              четвертого — форма відгуку.
            </p>
          )}
          {reviews.data?.map((t) => (
            <article className="panel" key={t.id}>
              <h3>{t.displayName}</h3>
              <p>Відвідано занять: {t.visits}</p>
              {t.review?.hidden && <p>Відгук прихований модератором.</p>}
              {t.canReview ? (
                <Form
                  busy={reviews.busy}
                  label={t.review ? "Оновити відгук" : "Залишити відгук"}
                  onSubmit={(f) =>
                    void reviews.run(() =>
                      api(base + "/reviews", "PUT", {
                        teacherId: t.id,
                        rating: Number(f.get("rating")),
                        text: f.get("text"),
                      }),
                    )
                  }
                >
                  <label>
                    Оцінка викладача
                    <select name="rating" defaultValue={t.review?.rating ?? 5}>
                      {[5, 4, 3, 2, 1].map((n) => (
                        <option value={n} key={n}>
                          {n} / 5
                        </option>
                      ))}
                    </select>
                  </label>
                  <label>
                    Ваш відгук
                    <textarea
                      name="text"
                      required
                      maxLength={2000}
                      defaultValue={t.review?.text}
                    />
                  </label>
                </Form>
              ) : (
                <p>
                  Відгук доступний після 4 занять; для дитини до 16 років його
                  залишають батьки.
                </p>
              )}
            </article>
          ))}
        </>
      )}
    </section>
  );
}

export function CertificateVerification() {
  const [code, setCode] = useState(
    new URLSearchParams(location.search).get("code") ?? "",
  );
  const [result, setResult] = useState<{
    moduleTitle: string;
    initialScore: number;
    finalScore: number;
    rank: string;
    issuedAt: string;
  } | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  async function verify() {
    setBusy(true);
    setError("");
    setResult(null);
    try {
      setResult(
        await api(`/certificates/verify/${encodeURIComponent(code.trim())}`),
      );
    } catch {
      setError(
        "Сертифікат із цим кодом не знайдено. Перевірте всі 32 символи.",
      );
    } finally {
      setBusy(false);
    }
  }
  return (
    <main className="portal certificate-verification">
      <h1>Перевірити сертифікат</h1>
      <Form busy={busy} label="Перевірити" onSubmit={() => void verify()}>
        <label>
          Код сертифіката
          <input
            value={code}
            onChange={(e) => setCode(e.target.value)}
            minLength={32}
            maxLength={32}
            required
            autoComplete="off"
          />
        </label>
      </Form>
      <Messages error={error} />
      {result && (
        <article className="panel">
          <h2>Сертифікат дійсний</h2>
          <h3>{result.moduleTitle}</h3>
          <p>
            Результат: {result.initialScore} → {result.finalScore}
          </p>
          <p>
            {levelLabel(result.rank)} · {date(result.issuedAt)}
          </p>
        </article>
      )}
    </main>
  );
}
