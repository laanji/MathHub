import { useEffect, useState, useRef } from "react";
import { givenName } from "../lib/labels";
import type { Account } from "../lib/types";

const links = [
  ["/", "Головна"],
  ["/courses", "Курси"],
  ["/teachers", "Наші викладачі"],
  ["/groups", "Групи та записи"],
  ["/payments", "Оплата"],
] as const;

export function SiteHeader({
  route,
  account,
  onSignOut,
}: {
  route: string;
  account: Account | null;
  onSignOut: () => void;
}) {
  const [open, setOpen] = useState(false);
  const headerRef = useRef<HTMLElement>(null);
  const toggleRef = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    if (!open) return;
    const close = (event: PointerEvent) => {
      if (!headerRef.current?.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener("pointerdown", close);
    return () => document.removeEventListener("pointerdown", close);
  }, [open]);
  useEffect(() => setOpen(false), [route]);
  const page = route.split("?")[0];
  return (
    <header
      ref={headerRef}
      className={"header site-header" + (account ? " has-account" : "")}
      onKeyDown={(e) => {
        if (e.key === "Escape" && open) {
          setOpen(false);
          toggleRef.current?.focus();
        }
      }}
    >
      <a className="brand" href="/" aria-label="MathHub — на головну">
        <img
          src="/brand/mathhub.png"
          alt="MathHub.ua"
          width="154"
          height="145"
        />
      </a>
      <button
        ref={toggleRef}
        className="site-menu-toggle"
        aria-label={open ? "Закрити меню" : "Відкрити меню"}
        aria-expanded={open}
        aria-controls="site-navigation"
        onClick={() => setOpen(!open)}
      >
        <svg
          width="22"
          height="22"
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.8"
          aria-hidden="true"
        >
          {open ? (
            <path d="m6 6 12 12M6 18 18 6" />
          ) : (
            <path d="M4 6h16M4 12h16M4 18h16" />
          )}
        </svg>
      </button>
      <nav
        id="site-navigation"
        className={open ? "is-open" : ""}
        aria-label="Головна навігація"
      >
        <ul>
          {links.map(([href, label]) => (
            <li key={href}>
              <a
                href={href}
                onClick={() => setOpen(false)}
                aria-current={
                  (href === "/" ? page === "/" : page === href)
                    ? "page"
                    : undefined
                }
              >
                {label}
              </a>
            </li>
          ))}
        </ul>
      </nav>
      <div className="site-account">
        {account?.role === "Student" && (
          <a
            className="header-rating"
            href="/progress"
            aria-label={
              account.mathScore === null
                ? "Рейтинг ще не визначено. Переглянути прогрес"
                : `Рейтинг знань: ${account.mathScore} зі 100. Переглянути прогрес`
            }
          >
            <span>Рейтинг</span>
            <strong>
              {account.mathScore === null ? "—" : account.mathScore}
              <small>/100</small>
            </strong>
          </a>
        )}
        <a
          className="header-cta account-identity"
          href={account ? "/account" : "/login"}
          title={account?.displayName}
        >
          {account ? (
            <>
              <span className="account-avatar" aria-hidden="true">
                {givenName(account.displayName).slice(0, 1)}
              </span>
              <span className="account-name">
                <strong>{givenName(account.displayName)}</strong>
                <small>
                  {account.role === "Administrator"
                    ? "Адміністратор"
                    : account.role === "Teacher"
                      ? "Викладач"
                      : account.role === "Support"
                        ? "Підтримка"
                        : "Мій простір"}
                </small>
              </span>
            </>
          ) : (
            "Увійти"
          )}
        </a>
        {account && (
          <button className="signout-button" onClick={onSignOut}>
            Вийти
          </button>
        )}
      </div>
    </header>
  );
}
