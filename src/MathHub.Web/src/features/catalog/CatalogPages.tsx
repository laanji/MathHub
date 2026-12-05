import { contextLabel } from "../../lib/labels";
import { useEffect, useRef, useState } from "react";
import { api } from "../../lib/api";
import type { Account, Course, Enrollment } from "../../lib/types";
import { EnrollmentCards } from "../account/EnrollmentCards";
import { CoursePrice, monthlyCoursePrice } from "../../components/CoursePrice";
import { CourseSymbol } from "../../components/CourseSymbol";
type Teacher = {
  id: string;
  displayName: string;
  subject: string;
  bio: string;
  photoPath: string;
  isPlaceholder: boolean;
};
type Payment = {
  id: string;
  enrollmentId?: string;
  courseTitle?: string;
  amount: number;
  status: string;
  gatewayReference: string;
  createdAt: string;
};
function useList<T>(path: string) {
  const [items, setItems] = useState<T[]>([]);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);
  async function load() {
    setError("");
    try {
      setItems(await api<T[]>(path));
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setLoading(false);
    }
  }
  useEffect(() => {
    void load();
  }, [path]);
  return { items, error, loading, load };
}
export function CoursesPage() {
  const { items, error, loading, load } = useList<Course>("/courses");
  const [search, setSearch] = useState("");
  const [context, setContext] = useState(
    new URLSearchParams(location.search).get("context") ?? "",
  );
  const [maxPrice, setMaxPrice] = useState("");
  const visibleCourses = items.filter(
    (c) =>
      (!context || c.context === context) &&
      (!maxPrice || monthlyCoursePrice(c.pricePerLesson) <= Number(maxPrice)) &&
      (c.title + " " + c.description)
        .toLowerCase()
        .includes(search.toLowerCase()),
  );
  return (
    <main className="portal courses-page">
      <h1>Курси математики</h1>
      <p>
        Оберіть напрям, зручний час і почніть навчання у мінігрупі. Оплата у
        навчальній версії тестова, без списання реальних коштів.
      </p>
      {error && (
        <p className="error" role="alert">
          {error} <button onClick={load}>Спробувати знову</button>
        </p>
      )}
      {loading && <p role="status">Завантажуємо курси…</p>}
      <div className="catalog-filters">
        <input
          aria-label="Пошук курсу"
          placeholder="Знайти курс…"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
        <select
          aria-label="Навчальний напрям"
          value={context}
          onChange={(e) => setContext(e.target.value)}
        >
          <option value="">Усі напрями</option>
          {Array.from(new Set(items.map((c) => c.context))).map((c) => (
            <option key={c} value={c}>
              {contextLabel(c)}
            </option>
          ))}
        </select>
        <input
          aria-label="Максимальний бюджет за 8 занять на місяць"
          type="number"
          min="0"
          placeholder="Бюджет на місяць до, грн"
          value={maxPrice}
          onChange={(e) => setMaxPrice(e.target.value)}
        />
      </div>
      {!loading && !error && visibleCourses.length === 0 && (
        <div className="catalog-empty" role="status">
          <h2>За цими умовами курсів немає</h2>
          <p>Змініть напрям, пошуковий запит або місячний бюджет.</p>
          <button
            className="button secondary"
            onClick={() => {
              setSearch("");
              setContext("");
              setMaxPrice("");
            }}
          >
            Скинути фільтри
          </button>
        </div>
      )}
      <div className="catalog-grid">
        {visibleCourses.map((c) => (
          <article className={"course-offer offer-" + c.context} key={c.id}>
            <div className="offer-topline">
              <span className="offer-icon">
                <CourseSymbol context={c.context} />
              </span>
              <span className="offer-context">{contextLabel(c.context)}</span>
            </div>
            <h2>{c.title}</h2>
            <p className="offer-description">{c.description}</p>
            <ul className="offer-facts">
              <li>Онлайн</li>
              <li>3–5 учнів</li>
            </ul>
            <div className="offer-schedule">
              <strong>Доступний час</strong>
              <ul>
                {c.slots.map((slot) => (
                  <li key={slot}>{slot}</li>
                ))}
              </ul>
            </div>
            <CoursePrice pricePerLesson={c.pricePerLesson} />
            <div className="offer-actions">
              <a
                className="button primary offer-cta"
                href={"/groups?course=" + c.id}
                aria-label={"Обрати групу та записатися: " + c.title}
              >
                Обрати групу та записатися
              </a>
              <a className="offer-test-link" href={"/payments?course=" + c.id}>
                Перевірити оплату
              </a>
            </div>
          </article>
        ))}
      </div>
    </main>
  );
}
export function TeachersPage() {
  const { items, error, loading, load } = useList<Teacher>("/teachers");
  return (
    <main className="portal teachers-page">
      <h1>Наші викладачі</h1>
      <p>Знайомтеся з викладачами математики MathHub.</p>
      {loading && <p role="status">Завантажуємо профілі…</p>}
      {error && (
        <p className="error" role="alert">
          {error} <button onClick={load}>Спробувати знову</button>
        </p>
      )}
      <div className="teacher-grid">
        {items.map((t, i) => (
          <article className="panel teacher-card" key={t.id}>
            <img
              className={"teacher-photo teacher-photo-" + i}
              src={t.photoPath}
              alt={t.displayName}
              loading="lazy"
            />
            {t.isPlaceholder && (
              <span className="status">Дані очікують уточнення</span>
            )}
            <h2>{t.displayName}</h2>
            <strong>{t.subject}</strong>
            <p>{t.bio}</p>
          </article>
        ))}
      </div>
    </main>
  );
}
export function SignInPrompt({ title }: { title: string }) {
  useEffect(() => {
    sessionStorage.setItem("mathhub-next", location.pathname + location.search);
  }, []);
  return (
    <main className="portal">
      <h1>{title}</h1>
      <section className="panel">
        <h2>Увійдіть у свій акаунт</h2>
        <p>
          Групи, записи й історія оплат прив’язані до користувача. Для резерву
          потрібен рейтинг знань; демонстрацію оплати можна пройти окремо.
        </p>
        <div className="page-actions">
          <a className="button primary" href="/login">
            Увійти
          </a>
          <a className="button secondary" href="/register">
            Реєстрація
          </a>
        </div>
      </section>
    </main>
  );
}
export function PaymentsPage({ account }: { account: Account }) {
  const [courses, setCourses] = useState<Course[]>([]);
  const [enrollments, setEnrollments] = useState<Enrollment[]>([]);
  const [demo, setDemo] = useState<Payment[]>([]);
  const [payments, setPayments] = useState<Payment[]>([]);
  const [course, setCourse] = useState(
    new URLSearchParams(location.search).get("course") ?? "",
  );
  const [scenario, setScenario] = useState("success");
  const [busy, setBusy] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const request = useRef<{ payload: string; id: string } | null>(null);
  async function load() {
    const [c, d, p, e] = await Promise.all([
      api<Course[]>("/courses"),
      api<Payment[]>("/billing/demo"),
      api<Payment[]>("/billing/payments"),
      account.role === "Student"
        ? api<Enrollment[]>("/student/enrollments")
        : Promise.resolve([]),
    ]);
    setCourses(c);
    setDemo(d);
    setPayments(p);
    setEnrollments(e);
    setCourse((v) => (c.some((x) => x.id === v) ? v : (c[0]?.id ?? "")));
  }
  useEffect(() => {
    load()
      .catch((e) => setError(e.message))
      .finally(() => setLoading(false));
  }, [account.id]);
  async function run(action: () => Promise<void>) {
    setBusy(true);
    setError("");
    setNotice("");
    try {
      await action();
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  async function checkout() {
    await run(async () => {
      const payload = course + scenario;
      if (request.current?.payload !== payload)
        request.current = { payload, id: crypto.randomUUID() };
      const result = await api<Payment>("/billing/demo", "POST", {
        courseId: course,
        scenario,
        requestId: request.current.id,
      });
      request.current = null;
      setNotice(
        result.status === "Succeeded"
          ? "Демонстраційну оплату підтверджено. Запис у групу не створено."
          : "Тестовий шлюз відхилив оплату. Кошти не списані, запис у групу не створено.",
      );
      await load();
    });
  }
  const under16 =
    account.role === "Student" &&
    new Date(account.birthDate) >
      new Date(new Date().setFullYear(new Date().getFullYear() - 16));
  return (
    <main className="portal">
      <span className="eyebrow">ТЕСТОВИЙ ПЛАТІЖНИЙ ШЛЮЗ</span>
      <h1>Оплата та квитанції</h1>
      <p>
        Усі операції тут тестові. Банківські реквізити не потрібні, реальні
        кошти не списуються.
      </p>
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
      <button
        className="button secondary"
        disabled={busy}
        onClick={() => run(load)}
      >
        Оновити дані
      </button>
      {loading ? (
        <p role="status">Завантажуємо оплати…</p>
      ) : (
        <>
          <section className="panel portal-section">
            <h2>Перевірка оплати без запису в групу</h2>
            <p>
              Окремий демонстраційний платіж за вибраний курс. Він зберігається
              в БД та історії нижче, але не займає місце й не підтверджує
              навчання. Діагностика для цього не потрібна.
            </p>
            {under16 ? (
              <p className="notice">
                До 16 років демонстрацію оплати проводить хтось із батьків у
                власному акаунті.
              </p>
            ) : (
              <>
                <label>
                  Демонстраційний курс
                  <select
                    value={course}
                    onChange={(e) => setCourse(e.target.value)}
                    disabled={busy}
                  >
                    {courses.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.title} · {c.pricePerLesson} грн
                      </option>
                    ))}
                  </select>
                </label>
                <label>
                  Відповідь тестового шлюзу
                  <select
                    value={scenario}
                    onChange={(e) => setScenario(e.target.value)}
                    disabled={busy}
                  >
                    <option value="success">Успішна оплата</option>
                    <option value="declined">Відхилена оплата</option>
                  </select>
                </label>
                <button
                  className="button primary"
                  disabled={busy || !course}
                  onClick={checkout}
                >
                  {busy ? "Обробляємо…" : "Виконати тестову оплату"}
                </button>
              </>
            )}
          </section>
          <section className="portal-section">
            <h2>Оплата резерву групи</h2>
            <p>
              Ця дія підтверджує вже створений резерв. Резерв діє 15 хвилин.
            </p>
            {account.role === "Student" ? (
              <>
                <EnrollmentCards
                  items={enrollments.filter((e) => e.status === "Reserved")}
                  busy={busy}
                  requiresParent={under16}
                  pay={(e) =>
                    run(async () => {
                      const result = await api<{
                        confirmed: boolean;
                        message: string;
                      }>("/student/enrollments/" + e.id + "/payment", "POST", {
                        requestId: crypto.randomUUID(),
                      });
                      setNotice(result.message);
                      await load();
                    })
                  }
                />
                <a
                  className="button secondary"
                  href={"/groups?course=" + course}
                >
                  Групи та мої записи
                </a>
              </>
            ) : (
              <p>
                Підтвердити резерв дитини можна в{" "}
                <a href="/account">батьківському кабінеті</a>.
              </p>
            )}
          </section>
          <section className="portal-section">
            <h2>Історія оплат резервів</h2>
            <PaymentList items={payments} />
          </section>
          <section className="portal-section">
            <h2>Демонстраційні квитанції без групи</h2>
            <PaymentList items={demo} />
          </section>
        </>
      )}
    </main>
  );
}
function PaymentList({ items }: { items: Payment[] }) {
  return (
    <div className="enrollment-list">
      {!items.length && <p>Операцій поки немає.</p>}
      {items.map((p) => (
        <article className="panel payment-receipt" key={p.id}>
          <span
            className={"status " + (p.status === "Succeeded" ? "success" : "")}
          >
            {p.status === "Succeeded"
              ? "Успішно"
              : p.status === "Declined"
                ? "Відхилено"
                : p.status}
          </span>
          <h3>
            {p.courseTitle ?? "Підтвердження резерву"} · {p.amount} грн
          </h3>
          <p>{new Date(p.createdAt).toLocaleString("uk-UA")}</p>
          <p>Квитанція: {p.id}</p>
          <p>Шлюз: {p.gatewayReference}</p>
          {p.enrollmentId && <p>Запис: {p.enrollmentId}</p>}
        </article>
      ))}
    </div>
  );
}
