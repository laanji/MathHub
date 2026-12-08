import { SchoolProgress } from "./SchoolProgress";
import { IndividualControls } from "./IndividualControls";
import { CancellationExceptions } from "./SchoolStaff";
import { DailyTask } from "../assessment/DailyTask";
import { systemText } from "../../lib/labels";
import { useEffect, useState, type FormEvent, type ReactNode } from "react";
import { api, logout, download } from "../../lib/api";
import type { Account, Child } from "../../lib/types";

export type Lesson = {
  format: "Group" | "Individual";
  studyMode: "Online" | "Offline";
  location: string;
  id: string;
  groupId: string;
  title: string;
  startsAt: string;
  durationMinutes: number;
  status: string;
  meetingUrl: string;
  recordingUrl: string;
};
export type Homework = {
  id: string;
  lessonId: string;
  title: string;
  description: string;
  dueAt: string;
  materialUrl: string;
};
export type Submission = {
  id: string;
  homeworkId: string;
  studentId: string;
  text: string;
  submittedAt: string;
  status: string;
  grade: number | null;
  feedback: string;
  fileId: string | null;
};
export const date = (value: string) =>
  new Date(value).toLocaleString("uk-UA", {
    dateStyle: "medium",
    timeStyle: "short",
    timeZone: "Europe/Kyiv",
  });
export const state: Record<string, string> = {
  Scheduled: "Заплановано",
  Completed: "Проведено",
  Cancelled: "Скасовано",
  Submitted: "Здано",
  Late: "Здано із запізненням",
  Graded: "Перевірено",
  Open: "Відкрите",
  InProgress: "У роботі",
  Closed: "Закрите",
  EnrollmentCredit: "Передплата заняття",
  TopUp: "Поповнення",
  Lesson: "Оплата заняття",
  Refund: "Повернення",
  LateCancellation: "Пізнє скасування",
  CancellationRefund: "Повернення за винятком",
};
export function useResource<T>(path: string) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState("");
  async function load() {
    setData(await api<T>(path));
  }
  useEffect(() => {
    let live = true;
    setData(null);
    setError("");
    api<T>(path)
      .then((d) => {
        if (live) setData(d);
      })
      .catch((e) => {
        if (live) setError(e.message);
      });
    return () => {
      live = false;
    };
  }, [path]);
  async function run(
    action: () => Promise<unknown>,
    success = "Зміни збережено.",
  ) {
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await action();
      await load();
      setNotice(success);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return { data, error, busy, notice, run, load };
}
export function Messages({
  error,
  notice,
}: {
  error: string;
  notice?: string;
}) {
  return (
    <>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      {notice && (
        <p className="notice" role="status">
          {notice}
        </p>
      )}
    </>
  );
}
export function Field({
  label,
  name,
  type = "text",
  value,
  required = true,
}: {
  label: string;
  name: string;
  type?: string;
  value?: string | number;
  required?: boolean;
}) {
  return (
    <label>
      {label}
      <input
        name={name}
        type={type}
        defaultValue={value}
        required={required}
        minLength={type === "password" && name !== "current" ? 8 : undefined}
        maxLength={
          type === "password" ? 72 : type === "text" ? 3000 : undefined
        }
      />
    </label>
  );
}
export function Form({
  children,
  onSubmit,
  busy,
  label = "Зберегти",
  submitDisabled = false,
}: {
  children: ReactNode;
  onSubmit: (f: FormData) => void;
  busy?: boolean;
  label?: string;
  submitDisabled?: boolean;
}) {
  return (
    <form
      className="workspace-form"
      onSubmit={(e: FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        onSubmit(new FormData(e.currentTarget));
      }}
    >
      <fieldset disabled={busy}>
        {children}
        <button
          className="button primary"
          type="submit"
          disabled={submitDisabled}
        >
          {busy ? "Зачекайте…" : label}
        </button>
      </fieldset>
    </form>
  );
}
export function WorkspaceNav({
  account,
  route,
}: {
  account: Account;
  route: string;
}) {
  const student = account.role === "Student" || account.role === "Parent";
  const overview =
    account.role === "Teacher"
      ? "/teaching"
      : account.role === "Administrator"
        ? "/management"
        : account.role === "Support"
          ? "/support"
          : "/account";
  const links = [
    ...(student
      ? [
          ["/account", "Огляд"],
          ["/learning", "Моє навчання"],
          ["/progress", "Прогрес"],
          ["/wallet", "Баланс"],
        ]
      : []),
    ...(account.role === "Teacher"
      ? [
          ["/teaching", "Заняття й роботи"],
          ["/bank", "Банк завдань"],
        ]
      : []),
    ...(account.role === "Administrator"
      ? [
          ["/management", "Керування"],
          ["/bank", "Банк завдань"],
          ["/audit", "Аудит"],
        ]
      : []),
    ["/notifications", "Сповіщення"],
    ["/support", "Підтримка"],
    ["/settings", "Налаштування"],
  ];
  const page =
    route.split("?")[0] === "/account" ? overview : route.split("?")[0];
  return (
    <nav className="workspace-nav personal-navigation" aria-label="Мій простір">
      <span className="workspace-nav-label">Мій простір</span>
      <ul>
        {links.map(([href, label]) => (
          <li key={href}>
            <a href={href} aria-current={page === href ? "page" : undefined}>
              {label}
            </a>
          </li>
        ))}
      </ul>
    </nav>
  );
}
export function StudentSelect({
  account,
  children,
}: {
  account: Account;
  children: (id: string) => ReactNode;
}) {
  const [list, setList] = useState<Child[]>([]);
  const [id, setId] = useState(account.role === "Student" ? account.id : "");
  const [error, setError] = useState("");
  useEffect(() => {
    if (account.role === "Parent")
      api<Child[]>("/parent/children")
        .then((d) => {
          const confirmed = d.filter((c) => c.confirmed);
          setList(confirmed);
          setId(confirmed[0]?.id ?? "");
        })
        .catch((e) => setError(e.message));
  }, [account.id]);
  return (
    <>
      <Messages error={error} />
      {account.role === "Parent" && (
        <label className="student-select">
          Дитина
          <select value={id} onChange={(e) => setId(e.target.value)}>
            <option value="">Оберіть дитину</option>
            {list.map((c) => (
              <option key={c.id} value={c.id}>
                {c.displayName}
              </option>
            ))}
          </select>
        </label>
      )}
      {id ? (
        children(id)
      ) : (
        <p className="empty-state">
          Спочатку підтвердьте зв’язок із дитиною у своєму кабінеті.
        </p>
      )}
    </>
  );
}
export function FileDownload({ id }: { id: string }) {
  const [error, setError] = useState("");
  return (
    <>
      <button
        className="button secondary"
        onClick={async () => {
          try {
            await download("/learning/files/" + id);
          } catch (e) {
            setError((e as Error).message);
          }
        }}
      >
        Завантажити вкладення
      </button>
      <Messages error={error} />
    </>
  );
}
export function LearningPage({
  student,
  readOnly,
}: {
  student: string;
  readOnly: boolean;
}) {
  const r = useResource<{
    lessons: Lesson[];
    homework: Homework[];
    submissions: Submission[];
    attendance: { lessonId: string; present: boolean }[];
    streak: number;
  }>("/learning/students/" + student);
  async function submit(id: string, f: FormData) {
    let fileId: string | undefined;
    const file = f.get("file") as File;
    if (file?.size) {
      if (file.size > 10 * 1024 * 1024)
        throw new Error("Файл перевищує 10 МБ.");
      const base64 = await new Promise<string>((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => resolve(String(reader.result).split(",")[1]);
        reader.onerror = () => reject(new Error("Не вдалося прочитати файл."));
        reader.readAsDataURL(file);
      });
      fileId = (
        await api<{ id: string }>("/learning/files", "POST", {
          name: file.name,
          base64,
        })
      ).id;
    }
    await api("/learning/homework/" + id + "/submissions", "POST", {
      text: f.get("text"),
      fileId,
    });
  }
  return (
    <>
      <Messages {...r} />
      {!r.data && !r.error && <p role="status">Завантажуємо навчання…</p>}
      {r.data && (
        <>
          <section className="workspace-summary">
            <h2>Розклад, практика й результат</h2>
            <p>
              Серія активності: <strong>{r.data.streak} дн.</strong> · Час
              занять за Києвом.
            </p>
          </section>
          <GroupConsent student={student} />
          <h2>Заняття</h2>
          {!r.data.lessons.length && (
            <p className="empty-state">
              Після підтвердження запису та формування групи викладач додасть
              розклад. Індивідуальні заняття доступні без очікування мінігрупи.
            </p>
          )}
          <div className="lesson-grid">
            {r.data.lessons.map((l) => (
              <article className="panel" key={l.id}>
                <span className="status">{state[l.status]}</span>
                <h3>{l.title}</h3>
                {l.location && <p>Місце заняття: {l.location}</p>}
                {l.format === "Individual" &&
                  l.status === "Scheduled" &&
                  new Date(l.startsAt).getTime() > Date.now() && (
                    <IndividualControls
                      lesson={l}
                      student={student}
                      onChanged={r.load}
                    />
                  )}
                <p>
                  {date(l.startsAt)} · {l.durationMinutes} хв
                </p>
                <div className="page-actions">
                  {l.meetingUrl && l.status === "Scheduled" && (
                    <a
                      className="button primary"
                      href={l.meetingUrl}
                      target="_blank"
                      rel="noreferrer"
                    >
                      Приєднатися
                    </a>
                  )}
                  {l.recordingUrl && (
                    <a
                      className="button secondary"
                      href={l.recordingUrl}
                      target="_blank"
                      rel="noreferrer"
                    >
                      Запис заняття
                    </a>
                  )}
                </div>
                {r.data?.attendance.some((a) => a.lessonId === l.id) && (
                  <p>
                    Відвідуваність:{" "}
                    {r.data?.attendance.find((a) => a.lessonId === l.id)
                      ?.present
                      ? "присутність підтверджено"
                      : "відсутність"}
                  </p>
                )}
              </article>
            ))}
          </div>
          <h2>Домашні завдання</h2>
          {!r.data.homework.length && (
            <p className="empty-state">
              Коли викладач опублікує завдання, воно з’явиться тут і в
              сповіщеннях.
            </p>
          )}
          {r.data.homework.map((h) => (
            <article className="panel homework-card" key={h.id}>
              <h3>{h.title}</h3>
              <p className="homework-deadline">Здати до {date(h.dueAt)}</p>
              <p className="preserve-lines">{h.description}</p>
              {h.materialUrl && (
                <a href={h.materialUrl} target="_blank" rel="noreferrer">
                  Матеріал до завдання
                </a>
              )}
              {!readOnly && (
                <details>
                  <summary>Здати або доповнити роботу</summary>
                  <Form
                    busy={r.busy}
                    label="Надіслати роботу"
                    onSubmit={(f) =>
                      void r.run(
                        () => submit(h.id, f),
                        "Роботу здано. Кожна повторна здача зберігається окремо.",
                      )
                    }
                  >
                    <label>
                      Відповідь
                      <textarea name="text" required maxLength={10000} />
                    </label>
                    <label>
                      Вкладення (PDF, PNG, JPEG, DOCX, до 10 МБ)
                      <input
                        name="file"
                        type="file"
                        accept=".pdf,.png,.jpg,.jpeg,.docx"
                      />
                    </label>
                  </Form>
                </details>
              )}
              {r.data?.submissions
                .filter((s) => s.homeworkId === h.id)
                .map((s) => (
                  <section className="submission" key={s.id}>
                    <strong>
                      {state[s.status]} · {date(s.submittedAt)}
                    </strong>
                    <p className="preserve-lines">{s.text}</p>
                    {s.fileId && <FileDownload id={s.fileId} />}{" "}
                    {s.grade !== null && (
                      <>
                        <p className="grade">{s.grade}/100</p>
                        <p>{s.feedback || "Без додаткового коментаря."}</p>
                      </>
                    )}
                  </section>
                ))}
            </article>
          ))}
        </>
      )}
    </>
  );
}
export function WalletPage({
  student,
  account,
}: {
  student: string;
  account: Account;
}) {
  const r = useResource<{
    balance: number;
    lowBalanceSince: string | null;
    transactions: {
      id: string;
      amount: number;
      kind: string;
      description: string;
      createdAt: string;
    }[];
  }>("/portal/students/" + student + "/wallet");
  const under16 =
    account.role === "Student" &&
    new Date(account.birthDate) >
      new Date(new Date().setFullYear(new Date().getFullYear() - 16));
  return (
    <>
      <Messages {...r} />
      {r.data && (
        <>
          <section className="workspace-summary">
            <h2>{r.data.balance.toLocaleString("uk-UA")} грн</h2>
            <p>
              Тестові кошти для навчального сценарію. Банківська картка не
              потрібна.
            </p>
            {r.data.lowBalanceSince && (
              <p className="error">
                Баланс потрібно поповнити. Початок пільгового періоду:{" "}
                {date(r.data.lowBalanceSince)}.
              </p>
            )}
          </section>
          {under16 ? (
            <p>Баланс поповнюють батьки у своєму кабінеті.</p>
          ) : (
            <section className="panel">
              <h3>Поповнити баланс</h3>
              <Form
                busy={r.busy}
                label="Виконати тестове поповнення"
                onSubmit={(f) =>
                  void r.run(
                    () =>
                      api("/portal/students/" + student + "/wallet", "POST", {
                        amount: Number(f.get("amount")),
                        scenario: f.get("scenario"),
                        requestId: crypto.randomUUID(),
                      }),
                    "Баланс поповнено.",
                  )
                }
              >
                <Field
                  label="Сума, грн"
                  name="amount"
                  type="number"
                  value={1000}
                />
                <label>
                  Сценарій
                  <select name="scenario">
                    <option value="success">Успішна оплата</option>
                    <option value="declined">Відхилена оплата</option>
                  </select>
                </label>
              </Form>
            </section>
          )}
          <h2>Історія операцій</h2>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th>Дата</th>
                  <th>Операція</th>
                  <th>Призначення</th>
                  <th>Сума</th>
                </tr>
              </thead>
              <tbody>
                {r.data.transactions.map((t) => (
                  <tr key={t.id}>
                    <td>{date(t.createdAt)}</td>
                    <td>{state[t.kind] ?? t.kind}</td>
                    <td>{t.description}</td>
                    <td>
                      {t.amount > 0 ? "+" : ""}
                      {t.amount} грн
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {!r.data.transactions.length && (
            <p className="empty-state">Операцій ще немає.</p>
          )}
        </>
      )}
    </>
  );
}
export function ProgressPage({
  student,
  readOnly,
}: {
  student: string;
  readOnly: boolean;
}) {
  const [dailyStreak, setDailyStreak] = useState<number | null>(null);
  const r = useResource<{
    history: { id: string; score: number; completedAt: string }[];
    topics: {
      topic: string;
      correct: number;
      total: number;
      mastered: boolean;
    }[];
    streak: number;
  }>("/portal/students/" + student + "/progress");
  return (
    <>
      <SchoolProgress key={student} student={student} readOnly={readOnly} />
      <Messages {...r} />
      {r.data && (
        <>
          <section className="workspace-summary">
            <h2>Серія активності: {dailyStreak ?? r.data.streak} дн.</h2>
            <p>
              Заняття, здача домашньої роботи або щоденна задача подовжують
              серію один раз на день за Києвом.
            </p>
          </section>
          {!readOnly && (
            <DailyTask mode="progress" onStreakChange={setDailyStreak} />
          )}
          <h2>Теми останнього тесту</h2>
          <p>
            Орієнтир за відповідями: від 70% правильних — засвоєно у межах цього
            тесту.
          </p>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th>Тема</th>
                  <th>Правильні</th>
                  <th>Результат</th>
                </tr>
              </thead>
              <tbody>
                {r.data.topics.map((t) => (
                  <tr key={t.topic}>
                    <td>{t.topic}</td>
                    <td>
                      {t.correct}/{t.total}
                    </td>
                    <td>{t.mastered ? "Засвоєно" : "Потрібна практика"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </>
  );
}
export function NotificationsPage() {
  const r = useResource<
    {
      id: string;
      title: string;
      body: string;
      read: boolean;
      createdAt: string;
    }[]
  >("/portal/notifications");
  return (
    <>
      <Messages {...r} />
      {r.data?.map((n) => (
        <article
          className={"panel notification " + (n.read ? "" : "unread")}
          key={n.id}
        >
          <small>{date(n.createdAt)}</small>
          <h3>{n.title}</h3>
          <p>{systemText(n.body)}</p>
          {!n.read && (
            <button
              className="button secondary"
              disabled={r.busy}
              onClick={() =>
                void r.run(() =>
                  api("/portal/notifications/" + n.id + "/read", "PUT"),
                )
              }
            >
              Позначити прочитаним
            </button>
          )}
        </article>
      ))}
      {r.data?.length === 0 && (
        <p className="empty-state">Нових сповіщень поки немає.</p>
      )}
    </>
  );
}
export function SupportPage({ account }: { account: Account }) {
  const staff = ["Support", "Administrator"].includes(account.role);
  const r = useResource<{
    tickets: {
      id: string;
      userId: string;
      subject: string;
      status: string;
      priority: string;
      createdAt: string;
    }[];
    messages: {
      id: string;
      ticketId: string;
      authorId: string;
      text: string;
      createdAt: string;
    }[];
  }>("/portal/tickets");
  return (
    <>
      {staff && <CancellationExceptions />}
      <Messages {...r} />
      {!staff && (
        <details className="panel">
          <summary>Нове звернення</summary>
          <Form
            busy={r.busy}
            label="Надіслати"
            onSubmit={(f) =>
              void r.run(() =>
                api("/portal/tickets", "POST", {
                  subject: f.get("subject"),
                  text: f.get("text"),
                }),
              )
            }
          >
            <Field label="Тема" name="subject" />
            <label>
              Опишіть питання
              <textarea name="text" required maxLength={5000} />
            </label>
          </Form>
        </details>
      )}
      {r.data?.tickets.map((t) => (
        <article className="panel ticket" key={t.id}>
          <span className="status">
            {state[t.status]} · {t.priority}
          </span>
          <h3>{t.subject}</h3>
          {staff && <SupportProfile id={t.userId} />}
          <div className="conversation">
            {r.data?.messages
              .filter((m) => m.ticketId === t.id)
              .map((m) => (
                <div key={m.id}>
                  <small>
                    {m.authorId === account.id ? "Ви" : "Співрозмовник"} ·{" "}
                    {date(m.createdAt)}
                  </small>
                  <p className="preserve-lines">{m.text}</p>
                </div>
              ))}
          </div>
          <Form
            busy={r.busy}
            label="Відповісти"
            onSubmit={(f) =>
              void r.run(() =>
                api("/portal/tickets/" + t.id + "/reply", "POST", {
                  text: f.get("text"),
                  status: f.get("status"),
                  priority: f.get("priority"),
                }),
              )
            }
          >
            <label>
              Повідомлення
              <textarea name="text" required maxLength={5000} />
            </label>
            {staff && (
              <>
                <label>
                  Статус
                  <select name="status" defaultValue={t.status}>
                    <option value="Open">Відкрите</option>
                    <option value="InProgress">У роботі</option>
                    <option value="Closed">Закрите</option>
                  </select>
                </label>
                <label>
                  Пріоритет
                  <select name="priority" defaultValue={t.priority}>
                    <option>Low</option>
                    <option>Normal</option>
                    <option>High</option>
                  </select>
                </label>
              </>
            )}
          </Form>
        </article>
      ))}
      {r.data?.tickets.length === 0 && (
        <p className="empty-state">Звернень поки немає.</p>
      )}
    </>
  );
}
function SupportProfile({ id }: { id: string }) {
  const [info, setInfo] = useState<{
    profile: {
      displayName: string;
      email: string;
      role: string;
      balance: number;
    };
    payments: { id: string; amount: number; description: string }[];
  } | null>(null);
  const [error, setError] = useState("");
  return (
    <details
      onToggle={(e) => {
        if (e.currentTarget.open && !info)
          api<typeof info>("/portal/support/users/" + id)
            .then(setInfo)
            .catch((e) => setError(e.message));
      }}
    >
      <summary>Профіль і платежі (лише перегляд)</summary>
      <Messages error={error} />
      {info && (
        <>
          <p>
            {info.profile.displayName} · {info.profile.email} ·{" "}
            {info.profile.role}
          </p>
          <p>Баланс: {info.profile.balance} грн</p>
          {info.payments.map((p) => (
            <p key={p.id}>
              {p.description}: {p.amount} грн
            </p>
          ))}
        </>
      )}
    </details>
  );
}
export function SettingsPage({
  account,
  onAccount,
}: {
  account: Account;
  onAccount: (a: Account) => void;
}) {
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  async function run(fn: () => Promise<void>) {
    setBusy(true);
    setError("");
    try {
      await fn();
      setNotice("Збережено.");
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <Messages error={error} notice={notice} />
      <div className="lesson-grid">
        <section className="panel">
          <h2>Особисті дані</h2>
          <p>{account.email}</p>
          <Form
            busy={busy}
            onSubmit={(f) =>
              void run(async () => {
                await api("/auth/profile", "PUT", {
                  displayName: f.get("displayName"),
                });
                onAccount(await api<Account>("/auth/me"));
              })
            }
          >
            <Field label="ПІБ" name="displayName" value={account.displayName} />
          </Form>
        </section>
        <section className="panel">
          <h2>Зміна пароля</h2>
          <p>Після зміни потрібно увійти знову на всіх пристроях.</p>
          <Form
            busy={busy}
            onSubmit={(f) =>
              void run(async () => {
                await api("/auth/password", "POST", {
                  currentPassword: f.get("current"),
                  newPassword: f.get("next"),
                });
                await logout();
                location.assign("/login");
              })
            }
          >
            <Field label="Поточний пароль" name="current" type="password" />
            <Field
              label="Новий пароль (від 8 символів)"
              name="next"
              type="password"
            />
          </Form>
        </section>
      </div>
    </>
  );
}
export function AccessPage() {
  // Older JSON mail escaped ampersands; accept links copied literally from those files.
  const query = location.search
    .slice(1)
    .replace(/(?:\\|%5c)u0026/gi, "&")
    .replace(/&amp;/g, "&");
  const params = new URLSearchParams(query);
  const token = params.get("token");
  const [verification, setVerification] = useState(
    params.get("purpose") === "Verify",
  );
  const purpose = params.get("purpose");
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  async function submit(f: FormData) {
    setBusy(true);
    setError("");
    try {
      await api(
        token ? "/auth/access" : verification ? "/auth/resend" : "/auth/forgot",
        "POST",
        token
          ? { token, password: f.get("password") }
          : { email: f.get("email") },
      );
      setNotice(
        token
          ? "Готово. Тепер можна увійти у свій акаунт."
          : verification
            ? "Перевірте пошту. Якщо адреса очікує підтвердження, ви отримаєте лист із новим посиланням."
            : "Перевірте пошту. Якщо акаунт із цією адресою існує, ви отримаєте лист із посиланням для відновлення пароля.",
      );
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <main className="portal narrow">
      <section className="panel">
        <h1>
          {token
            ? purpose === "Verify"
              ? "Підтвердження email"
              : "Встановіть пароль"
            : verification
              ? "Підтвердження email"
              : "Відновлення доступу"}
        </h1>
        <Messages error={error} notice={notice} />
        {!token && (
          <label className="checkbox">
            <input
              type="checkbox"
              checked={verification}
              onChange={(e) => setVerification(e.target.checked)}
            />
            Повторно надіслати підтвердження email
          </label>
        )}
        {!notice && (
          <Form
            onSubmit={(f) => void submit(f)}
            busy={busy}
            label={token ? "Підтвердити" : "Надіслати посилання"}
          >
            {token ? (
              purpose !== "Verify" && (
                <Field
                  label="Новий пароль (від 8 символів)"
                  name="password"
                  type="password"
                />
              )
            ) : (
              <Field label="Email" name="email" type="email" />
            )}
          </Form>
        )}
        {token && (
          <p>
            <a
              href={purpose === "Verify" ? "/access?purpose=Verify" : "/access"}
            >
              Запросити нове посилання
            </a>
          </p>
        )}
        <p>
          Посилання підтверджує email або встановлює пароль. Для наступних
          входів воно не потрібне.
        </p>
        <a href="/login">Повернутися до входу</a>
      </section>
    </main>
  );
}

function GroupConsent({ student }: { student: string }) {
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  return (
    <details className="panel">
      <summary>Не вдається дочекатися групи?</summary>
      <p>
        Після 7 діб можна погодитися на різницю рейтингу знань до 10 балів.
        Група стане розширеною лише за згодою всіх її учасників. До 16 років
        згоду надають батьки.
      </p>
      <Messages error={error} notice={message} />
      <button
        className="button secondary"
        disabled={busy}
        onClick={async () => {
          setBusy(true);
          setError("");
          try {
            await api("/portal/students/" + student + "/group-consent", "POST");
            setMessage(
              "Згоду збережено. Розширення чинної групи залежить від згоди решти учасників.",
            );
          } catch (e) {
            setError((e as Error).message);
          } finally {
            setBusy(false);
          }
        }}
      >
        Погодитися на розширений підбір
      </button>
    </details>
  );
}
