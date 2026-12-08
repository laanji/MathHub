import { CertificateVerification } from "./features/workspace/SchoolProgress";
import { currentRoute, installNavigation, navigate } from "./lib/router";
import { pageDefinitions, updatePageMetadata } from "./lib/pageMetadata";
import { SiteFooter } from "./components/SiteFooter";
import { SiteHeader } from "./components/SiteHeader";
import "./site-polish.css";
import "./core-completion.css";
import "./srs-experience.css";
import "./ux-navigation.css";
import { GuestPractice } from "./features/assessment/GuestPractice";
import {
  WorkspaceNav,
  StudentSelect,
  LearningPage,
  ProgressPage,
  WalletPage,
  NotificationsPage,
  SupportPage,
  SettingsPage,
  AccessPage,
} from "./features/workspace/Workspace";
import {
  TeachingPage,
  ManagementPage,
  AuditPage,
} from "./features/workspace/StaffWorkspace";
import "./workspace.css";
import { useEffect, useState, useRef } from "react";
import { Landing } from "./Landing";
import { api, initializeSession, logout } from "./lib/api";
import type { Account } from "./lib/types";
import { AuthPage } from "./features/account/AuthPage";
import { StudentDashboard } from "./features/account/StudentDashboard";
import { ParentDashboard } from "./features/account/ParentDashboard";
import { AdminBank } from "./features/account/AdminBank";
import "./portal.css";
import {
  CoursesPage,
  TeachersPage,
  PaymentsPage,
  SignInPrompt,
} from "./features/catalog/CatalogPages";
export function App() {
  const [route, setRoute] = useState(currentRoute);
  const [account, setAccount] = useState<Account | null>(null);
  const [ready, setReady] = useState(false);
  const previousPage = useRef(route.split("?")[0]);
  useEffect(() => {
    const page = route.split("?")[0];
    if (previousPage.current === page) return;
    previousPage.current = page;
    const heading = document.querySelector<HTMLElement>("main h1");
    if (heading) {
      heading.tabIndex = -1;
      heading.focus({ preventScroll: true });
    }
    window.scrollTo({ top: 0, left: 0, behavior: "instant" });
  }, [route]);
  useEffect(() => {
    const change = () => {
      setRoute(currentRoute());
      window.scrollTo({ top: 0, left: 0, behavior: "instant" });
    };
    const uninstall = installNavigation(change);
    initializeSession()
      .then(async (ok) => {
        if (ok) setAccount(await api<Account>("/auth/me"));
      })
      .catch(() => setAccount(null))
      .finally(() => setReady(true));
    return uninstall;
  }, []);
  useEffect(
    () => updatePageMetadata(route, account?.role),
    [route, account?.role],
  );
  useEffect(() => {
    if (route.split("?")[0] !== "/account" || !account) return;
    const path =
      account.role === "Administrator"
        ? "/management"
        : account.role === "Teacher"
          ? "/teaching"
          : account.role === "Support"
            ? "/support"
            : null;
    if (path) navigate(path, true);
  }, [route, account?.role]);
  useEffect(() => {
    const path = route.split("?")[0];
    if (
      ready &&
      !account &&
      pageDefinitions[path] &&
      !pageDefinitions[path].indexable &&
      !["/login", "/register", "/access"].includes(path)
    )
      sessionStorage.setItem("mathhub-next", route);
  }, [route, account, ready]);
  async function signOut() {
    await logout();
    setAccount(null);
    navigate("/login");
  }
  const header = (
    <SiteHeader
      route={route}
      account={account}
      onSignOut={() => {
        void signOut().catch(() => {
          setAccount(null);
          navigate("/login");
        });
      }}
    />
  );
  if (route.split("?")[0] === "/")
    return (
      <>
        <div className="site-shell">{header}</div>
        {account && <WorkspaceNav account={account} route={route} />}
        <Landing account={account} ready={ready} />
      </>
    );
  const page = route.split("?")[0];
  const register = page === "/register";
  const titles: Record<string, string> = {
    "/learning": "Моє навчання",
    "/progress": "Мій прогрес",
    "/wallet": "Баланс і операції",
    "/notifications": "Сповіщення",
    "/support": "Підтримка",
    "/settings": "Налаштування акаунта",
    "/teaching": "Кабінет викладача",
    "/management": "Керування платформою",
    "/audit": "Журнал аудиту",
  };
  const effectivePage =
    page === "/account" && account?.role === "Teacher"
      ? "/teaching"
      : page === "/account" && account?.role === "Administrator"
        ? "/management"
        : page === "/account" && account?.role === "Support"
          ? "/support"
          : page;
  const title = titles[effectivePage];
  const authRoute = register || page === "/login";
  const restricted: Record<string, string[]> = {
    "/management": ["Administrator"],
    "/audit": ["Administrator"],
    "/bank": ["Administrator", "Teacher"],
    "/teaching": ["Teacher"],
    "/learning": ["Student", "Parent"],
    "/progress": ["Student", "Parent"],
    "/wallet": ["Student", "Parent"],
    "/groups": ["Student", "Parent"],
  };
  const forbidden =
    account && restricted[page] && !restricted[page].includes(account.role);

  return (
    <>
      <div className="site-shell">{header}</div>
      {account && <WorkspaceNav account={account} route={route} />}
      {forbidden ? (
        <main className="portal">
          <h1>Немає доступу до цього розділу</h1>
          <p>Оберіть доступний розділ у меню свого акаунта.</p>
          <a className="button primary" href="/account">
            Мій простір
          </a>
        </main>
      ) : !pageDefinitions[page] ? (
        <main className="portal">
          <h1>Сторінку не знайдено</h1>
          <p>Перевірте адресу або оберіть потрібний розділ у меню.</p>
          <a className="button primary" href="/">
            На головну
          </a>
        </main>
      ) : page === "/certificate" ? (
        <CertificateVerification />
      ) : page === "/practice" ? (
        <GuestPractice />
      ) : page === "/access" ? (
        <AccessPage key={route} />
      ) : title && account ? (
        <main className="portal workspace">
          <h1>{title}</h1>
          {effectivePage === "/learning" &&
          ["Student", "Parent"].includes(account.role) ? (
            <StudentSelect account={account}>
              {(id) => (
                <LearningPage
                  key={id}
                  student={id}
                  readOnly={account.role === "Parent"}
                />
              )}
            </StudentSelect>
          ) : effectivePage === "/progress" &&
            ["Student", "Parent"].includes(account.role) ? (
            <StudentSelect account={account}>
              {(id) => (
                <ProgressPage
                  key={id}
                  student={id}
                  readOnly={account.role === "Parent"}
                />
              )}
            </StudentSelect>
          ) : effectivePage === "/wallet" &&
            ["Student", "Parent"].includes(account.role) ? (
            <StudentSelect account={account}>
              {(id) => <WalletPage key={id} student={id} account={account} />}
            </StudentSelect>
          ) : effectivePage === "/notifications" ? (
            <NotificationsPage />
          ) : effectivePage === "/support" ? (
            <SupportPage account={account} />
          ) : effectivePage === "/settings" ? (
            <SettingsPage account={account} onAccount={setAccount} />
          ) : effectivePage === "/teaching" && account.role === "Teacher" ? (
            <TeachingPage />
          ) : effectivePage === "/management" &&
            account.role === "Administrator" ? (
            <ManagementPage />
          ) : effectivePage === "/audit" && account.role === "Administrator" ? (
            <AuditPage />
          ) : (
            <p>Цей розділ недоступний для вашої ролі.</p>
          )}
        </main>
      ) : page === "/bank" &&
        account &&
        ["Teacher", "Administrator"].includes(account.role) ? (
        <AdminBank />
      ) : page === "/courses" ? (
        <CoursesPage />
      ) : page === "/teachers" ? (
        <TeachersPage />
      ) : !ready ? (
        <main className="portal">
          <p role="status">Перевіряємо сесію…</p>
        </main>
      ) : (page === "/groups" || page === "/payments") && !account ? (
        <SignInPrompt
          title={page === "/groups" ? "Групи та мої записи" : "Оплата"}
        />
      ) : page === "/payments" && account ? (
        <PaymentsPage account={account} />
      ) : authRoute || !account ? (
        <AuthPage
          key={register ? "register" : "login"}
          register={register}
          onSignedIn={setAccount}
        />
      ) : account.role === "Student" ? (
        <StudentDashboard
          key={page}
          account={account}
          onAccount={setAccount}
          groupsOnly={page === "/groups"}
        />
      ) : account.role === "Parent" ? (
        <ParentDashboard account={account} />
      ) : (
        <AdminBank />
      )}
      <SiteFooter />
    </>
  );
}
