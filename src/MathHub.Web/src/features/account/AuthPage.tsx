import { navigate, safeReturnPath } from "../../lib/router";
import { useState, type FormEvent } from "react";
import { api, login } from "../../lib/api";
import type { Account } from "../../lib/types";
export function AuthPage({
  register,
  onSignedIn,
}: {
  register: boolean;
  onSignedIn: (a: Account) => void;
}) {
  const [role, setRole] = useState("Student");
  const [birth, setBirth] = useState("");
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [requiresParent, setRequiresParent] = useState(false);
  const [busy, setBusy] = useState(false);
  const under16 =
    !!birth &&
    new Date(birth) >
      new Date(new Date().setFullYear(new Date().getFullYear() - 16));
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const data = new FormData(event.currentTarget);
    setBusy(true);
    setError("");
    setNotice("");
    try {
      const email = String(data.get("email"));
      const password = String(data.get("password"));
      if (register) {
        const result = await api<{
          message: string;
          requiresParent: boolean;
          requiresEmail: boolean;
        }>("/auth/register", "POST", {
          email,
          password,
          displayName: data.get("displayName"),
          birthDate: data.get("birthDate"),
          role,
          parentEmail: data.get("parentEmail") || null,
          consent: data.get("consent") === "on",
        });
        if (result.requiresParent || result.requiresEmail) {
          setRequiresParent(result.requiresParent);
          setNotice(
            "Щоб завершити реєстрацію, відкрийте лист із підтвердженням і перейдіть за посиланням.",
          );
          return;
        }
      }
      await login(email, password);
      onSignedIn(await api<Account>("/auth/me"));
      const next = sessionStorage.getItem("mathhub-next");
      sessionStorage.removeItem("mathhub-next");
      navigate(safeReturnPath(next));
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  return (
    <main className="portal auth-layout">
      <aside className="auth-intro">
        <h1>{register ? "Реєстрація в MathHub" : "Вхід до MathHub"}</h1>
        <p>
          {register
            ? "Акаунт учня зберігає результати діагностики, записи на курси та домашні роботи. Батьківський акаунт дає доступ до навчання й оплат дитини."
            : "Одна форма входу для учнів, батьків і працівників. Доступні розділи визначаються роллю акаунта."}
        </p>
        <p className="auth-role-help">
          Викладачі й консультанти отримують запрошення від адміністратора.
        </p>
        <a href="/">← На головну</a>
      </aside>
      <section className="panel auth-form">
        <h2>{register ? "Створити акаунт" : "Увійти в акаунт"}</h2>
        <p>
          {register
            ? "Заповніть дані та підтвердьте email після реєстрації."
            : "Увійдіть, щоб продовжити навчальний шлях."}
        </p>
        <div className="auth-support-links">
          <a href="/access">Забули пароль?</a>
          <a href="/access?purpose=Verify">Не підтверджено email?</a>
        </div>
        <div className="tabs">
          <a className={!register ? "selected" : ""} href="/login">
            Вхід
          </a>
          <a className={register ? "selected" : ""} href="/register">
            Реєстрація
          </a>
        </div>
        {notice ? (
          <div className="notice" role="status">
            <h3>Перевірте пошту</h3>
            <p>{notice}</p>

            <p>
              <a href="/access?purpose=Verify">
                Надіслати нове підтвердження email
              </a>
            </p>
            <p>
              <a
                className="button primary"
                href="/login"
                onClick={() => setNotice("")}
              >
                Перейти до входу
              </a>
            </p>
            {requiresParent && (
              <p>
                Для учня до 16 років також потрібен акаунт батьків і
                підтвердження зв’язку.{" "}
                <a
                  href="/register"
                  onClick={() => {
                    setNotice("");
                    setRole("Parent");
                    setBirth("");
                  }}
                >
                  Створити акаунт батьків
                </a>
              </p>
            )}
          </div>
        ) : (
          <form onSubmit={submit}>
            {register && (
              <>
                <label>
                  Я реєструюся як
                  <select
                    value={role}
                    onChange={(e) => setRole(e.target.value)}
                  >
                    <option value="Student">Учень / учениця</option>
                    <option value="Parent">Хтось із батьків / опікун</option>
                  </select>
                </label>
                <label>
                  Прізвище, ім’я та по батькові
                  <input
                    name="displayName"
                    placeholder="Друченко Олексій Сергійович"
                    autoComplete="name"
                    required
                    maxLength={100}
                  />
                </label>
                <label>
                  Дата народження
                  <input
                    type="date"
                    name="birthDate"
                    value={birth}
                    onChange={(e) => setBirth(e.target.value)}
                    required
                    max={new Date().toISOString().slice(0, 10)}
                  />
                </label>
              </>
            )}
            <label>
              Email
              <input
                type="email"
                name="email"
                autoComplete="email"
                required
                maxLength={254}
              />
            </label>
            <label>
              Пароль
              <input
                type="password"
                name="password"
                autoComplete={register ? "new-password" : "current-password"}
                required
                minLength={register ? 8 : undefined}
                maxLength={72}
              />
              {register && (
                <small>
                  Щонайменше 8 символів. Пароль не надсилається в листах.
                </small>
              )}
            </label>
            {register && role === "Student" && under16 && (
              <label>
                Email батьків / опікуна
                <input type="email" name="parentEmail" required />
                <small>
                  До 16 років акаунт активується після підтвердження батьками.
                </small>
              </label>
            )}
            {register && (
              <label className="checkbox">
                <input type="checkbox" name="consent" required />
                Погоджуюся на обробку наданих даних для роботи навчального
                акаунта.
              </label>
            )}
            {error && (
              <p className="error" role="alert">
                {error}
              </p>
            )}
            <button className="button primary full" disabled={busy}>
              {busy
                ? "Зачекайте…"
                : register
                  ? "Створити акаунт →"
                  : "Увійти →"}
            </button>
          </form>
        )}
      </section>
    </main>
  );
}
