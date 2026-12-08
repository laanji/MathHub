import { useEffect, useState } from "react";
import { DailyTask } from "./features/assessment/DailyTask";
import { SiteFooter } from "./components/SiteFooter";
import { api } from "./lib/api";
import type { Account, Course } from "./lib/types";
import { contextLabel } from "./lib/labels";
import { CoursePrice } from "./components/CoursePrice";
import { CourseSymbol } from "./components/CourseSymbol";
import {
  LearningExperience,
  EnrollmentJourney,
  LandingTeachers,
  TuitionOverview,
  PracticeInvitation,
  LandingFaq,
  ContactReservation,
} from "./features/landing/LearningSections";
export function Landing({
  account,
  ready,
}: {
  account: Account | null;
  ready: boolean;
}) {
  const [courses, setCourses] = useState<Course[]>([]);
  const [error, setError] = useState("");
  useEffect(() => {
    let live = true;
    api<Course[]>("/courses")
      .then((items) => {
        if (live)
          setCourses(
            items
              .filter((c) => !/демонстрац|тестов|перевірк/i.test(c.title))
              .sort(
                (a, b) =>
                  Number(
                    b.format === "Group" &&
                      (b.comparisonPrice ?? 0) > b.pricePerLesson,
                  ) -
                    Number(
                      a.format === "Group" &&
                        (a.comparisonPrice ?? 0) > a.pricePerLesson,
                    ) || a.pricePerLesson - b.pricePerLesson,
              )
              .slice(0, 3),
          );
      })
      .catch(() => {
        if (live) setError("Не вдалося завантажити курси.");
      });
    return () => {
      live = false;
    };
  }, []);
  return (
    <>
      <main className="landing-home">
        <section className="hero hero-refined">
          <div className="hero-copy">
            <h1>
              Математика
              <br />у <span>своєму</span>
              <br />
              темпі<span className="pink-period">.</span>
            </h1>
            <p className="hero-description">
              Визначте свій рівень, оберіть курс і навчайтеся в мінігрупі з
              близькими знаннями.
            </p>
            <div className="hero-actions">
              <a className="button primary" href="/account">
                Пройти діагностику
              </a>
              <a className="button secondary" href="/courses">
                Переглянути курси
              </a>
            </div>
          </div>
          <DailyTask
            key={account?.id ?? "guest"}
            account={account}
            ready={ready}
          />
        </section>
        <section className="section course-showcase" id="courses">
          <div className="section-heading">
            <div>
              <h2>Знайдіть свій курс</h2>
              <p>
                Від базових навичок до олімпіадних задач. Очні й дистанційні
                заняття, індивідуально або в групі — обирайте свій формат.
              </p>
            </div>
            <a className="button secondary" href="/courses">
              Переглянути всі курси
            </a>
          </div>
          {error && (
            <p role="status">
              {error} <a href="/courses">Відкрити каталог</a>
            </p>
          )}
          <div className="courses">
            {courses.map((c) => (
              <article key={c.id} className={"course-offer offer-" + c.context}>
                <div className="offer-topline">
                  <span className="offer-icon">
                    <CourseSymbol context={c.context} />
                  </span>
                  <span className="offer-context">
                    {contextLabel(c.context)}
                  </span>
                </div>
                <h3>{c.title}</h3>
                <p className="offer-description">{c.description}</p>
                <ul className="offer-facts">
                  <li>{c.studyMode === "Offline" ? "Очно" : "Онлайн"}</li>
                  <li>
                    {c.format === "Individual" ? "Індивідуально" : "3–5 учнів"}
                  </li>
                </ul>
                <CoursePrice
                  pricePerLesson={c.pricePerLesson}
                  comparisonPrice={c.comparisonPrice ?? undefined}
                  individual={c.format === "Individual"}
                />
                <a
                  className="button primary offer-cta"
                  href={"/courses?context=" + encodeURIComponent(c.context)}
                  aria-label={"Обрати розклад і записатися: " + c.title}
                >
                  Обрати розклад і записатися
                </a>
              </article>
            ))}
          </div>
          <a className="course-format-link" href="/support">
            Потрібен інший формат? Обговорімо його
          </a>
        </section>
        <LearningExperience />
        <EnrollmentJourney />
        <LandingTeachers />
        <TuitionOverview courses={courses} />
        <PracticeInvitation />
        <LandingFaq />
        <ContactReservation />
      </main>
      <SiteFooter />
    </>
  );
}
