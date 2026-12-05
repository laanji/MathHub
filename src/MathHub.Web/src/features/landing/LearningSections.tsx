import { useEffect, useState } from "react";
import { api } from "../../lib/api";
import { monthlyCoursePrice } from "../../components/CoursePrice";
import type { Course } from "../../lib/types";

type IconName = "level" | "calendar" | "book" | "feedback" | "group";
function LearningIcon({ name }: { name: IconName }) {
  const paths = {
    level: (
      <>
        <path d="M5 19V5m0 14h14M9 14l4-5 3 3 4-7" />
      </>
    ),
    calendar: (
      <>
        <rect x="4" y="5" width="16" height="16" rx="3" />
        <path d="M8 3v4m8-4v4M4 10h16m-11 5h2m3 0h2" />
      </>
    ),
    book: (
      <>
        <path d="M12 6c-3-2-6-2-9-1v14c3-1 6-1 9 1m0-14c3-2 6-2 9-1v14c-3-1-6-1-9 1V6Z" />
      </>
    ),
    feedback: (
      <>
        <path d="M20 11a8 8 0 0 1-8 8H5l-3 3V11a9 9 0 0 1 18 0Z" />
        <path d="m8 11 3 3 5-6" />
      </>
    ),
    group: (
      <>
        <circle cx="9" cy="8" r="3" />
        <path d="M3 20v-2a6 6 0 0 1 12 0v2m1-15a3 3 0 0 1 0 6m2 3a5 5 0 0 1 3 5v1" />
      </>
    ),
  };
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {paths[name]}
    </svg>
  );
}

const solution = [
  {
    title: "Знайдімо невідоме",
    formula: "4(x + 2) = 20",
    explanation: "З чого почати? Спростімо рівняння — по одній дії за раз.",
  },
  {
    title: "Ділимо обидві частини на 4",
    formula: "x + 2 = 5",
    explanation: "Щоб зберегти рівність, виконуємо однакову дію з обох боків.",
  },
  {
    title: "Віднімаємо 2 з обох частин",
    formula: "x = 3",
    explanation: "Невідоме залишилося саме. Тепер перевіримо відповідь.",
  },
  {
    title: "Перевіряємо підстановкою",
    formula: "4 · (3 + 2) = 20",
    explanation:
      "Ліва й права частини рівні. Отже, x = 3 — правильна відповідь.",
  },
];

function EquationWalkthrough() {
  const [step, setStep] = useState(0);
  const current = solution[step];
  return (
    <div className="equation-visual">
      <div className="equation-visual-top">
        <span>Розбір на прикладі</span>
        <span>Алгебра</span>
      </div>
      <div className="equation-grid" aria-live="polite" aria-atomic="true">
        <span className="equation-step-title">{current.title}</span>
        <strong>{current.formula}</strong>
        <span className="equation-check">
          {step === 3 ? "Розв’язок знайдено" : "Розуміємо кожну дію"}
        </span>
      </div>
      <p className="equation-explanation">{current.explanation}</p>
      <div className="equation-controls">
        <div className="equation-dots" aria-label="Кроки розв’язання">
          {solution.map((item, i) => (
            <button
              key={item.title}
              aria-label={`Крок ${i + 1}: ${item.title}`}
              aria-current={step === i ? "step" : undefined}
              onClick={() => setStep(i)}
            >
              {i + 1}
            </button>
          ))}
        </div>
        <button
          className="equation-next"
          onClick={() => setStep(step === 3 ? 0 : step + 1)}
        >
          {step === 3 ? "Ще раз" : "Наступний крок"}
        </button>
      </div>
    </div>
  );
}

export function LearningExperience() {
  const features: { icon: IconName; title: string; text: string }[] = [
    {
      icon: "group",
      title: "Близький рівень у групі",
      text: "У мінігрупі 3–5 учнів. Враховуємо вік і результати діагностики.",
    },
    {
      icon: "book",
      title: "Від пояснення до практики",
      text: "Розбираємо тему, розв’язуємо приклади й закріплюємо матеріал у домашніх роботах.",
    },
    {
      icon: "calendar",
      title: "Розклад у вашому кабінеті",
      text: "Час занять, матеріали й домашні завдання зібрані в одному місці.",
    },
    {
      icon: "feedback",
      title: "Зворотний зв’язок",
      text: "Переглядайте оцінки та коментарі викладача до виконаних робіт.",
    },
  ];
  return (
    <section
      className="section home-learning"
      id="learning-format"
      aria-labelledby="learning-format-title"
    >
      <div className="home-section-heading">
        <div>
          <span className="home-kicker">Математика, яку розумієш</span>
          <h2 id="learning-format-title">Як проходять заняття</h2>
        </div>
        <p>
          Пояснення, практика й підтримка викладача — крок за кроком до
          самостійного розв’язання.
        </p>
      </div>
      <div className="home-learning-layout">
        <EquationWalkthrough />
        <dl className="learning-facts">
          {features.map((feature) => (
            <div key={feature.title}>
              <dt>
                <span className="learning-fact-icon">
                  <LearningIcon name={feature.icon} />
                </span>
                <span>{feature.title}</span>
              </dt>
              <dd>{feature.text}</dd>
            </div>
          ))}
        </dl>
      </div>
    </section>
  );
}

function LearningSpaceVisual() {
  return (
    <div
      className="learning-space-visual"
      aria-label="Схема навчального простору MathHub"
    >
      <div className="space-visual-brand">
        MathHub<span>.ua</span>
      </div>
      <h3>Ваш навчальний простір</h3>
      <p>Усе важливе між заняттями — поруч.</p>
      <div className="space-visual-grid">
        {(
          [
            ["level", "Мій рівень", "Діагностика та історія результатів"],
            ["calendar", "Мій розклад", "Найближчі заняття й матеріали"],
            ["book", "Моя практика", "Домашні роботи та щоденна задача"],
            ["feedback", "Мій результат", "Оцінки й пояснення викладача"],
          ] as const
        ).map(([icon, title, description]) => (
          <div key={title}>
            <LearningIcon name={icon} />
            <strong>{title}</strong>
            <span>{description}</span>
          </div>
        ))}
      </div>
      <a className="button secondary" href="/account">
        Відкрити свій простір
      </a>
    </div>
  );
}

export function EnrollmentJourney() {
  const steps = [
    {
      title: "Створіть акаунт",
      text: "Оберіть акаунт учня або батьків і підтвердьте email.",
      link: "/register",
      action: "Зареєструватися",
    },
    {
      title: "Дізнайтеся свій рівень",
      text: "Пройдіть діагностику — вона допоможе підібрати групу.",
      link: "/account",
      action: "Пройти діагностику",
    },
    {
      title: "Оберіть курс і розклад",
      text: "Знайдіть потрібний напрям і зручний час занять.",
      link: "/courses",
      action: "Обрати курс",
    },
    {
      title: "Підтвердьте запис",
      text: "Зарезервуйте місце та підтвердьте оплату в кабінеті.",
    },
    {
      title: "Починайте навчання",
      text: "Стежте за розкладом, виконуйте завдання й отримуйте зворотний зв’язок.",
    },
  ];
  return (
    <section
      className="section home-enrollment"
      id="approach"
      aria-labelledby="enrollment-title"
    >
      <div className="home-section-heading">
        <div>
          <span className="home-kicker">Від першого кроку до заняття</span>
          <h2 id="enrollment-title">Як почати навчання в MathHub</h2>
        </div>
      </div>
      <div className="home-enrollment-layout">
        <ol className="enrollment-timeline">
          {steps.map((step, i) => (
            <li key={step.title}>
              <span className="timeline-number" aria-hidden="true">
                {i + 1}
              </span>
              <div>
                <h3>{step.title}</h3>
                <p>{step.text}</p>
                {step.link && <a href={step.link}>{step.action}</a>}
              </div>
            </li>
          ))}
        </ol>
        <LearningSpaceVisual />
      </div>
    </section>
  );
}

type TeacherSummary = {
  id: string;
  displayName: string;
  subject: string;
  bio: string;
};
export function LandingTeachers() {
  const [teachers, setTeachers] = useState<TeacherSummary[]>([]);
  useEffect(() => {
    let active = true;
    api<TeacherSummary[]>("/teachers")
      .then((items) => {
        if (active) setTeachers(items.slice(0, 3));
      })
      .catch(() => {});
    return () => {
      active = false;
    };
  }, []);
  return (
    <section
      className="section home-teachers"
      aria-labelledby="home-teachers-title"
    >
      <div className="home-section-heading">
        <div>
          <span className="home-kicker">Навчаємося разом</span>
          <h2 id="home-teachers-title">
            Викладачі, які допоможуть розібратися
          </h2>
        </div>
        <a className="button secondary" href="/teachers">
          Знайомтеся з командою
        </a>
      </div>
      <div className="home-teacher-list">
        {teachers.map((teacher) => (
          <article key={teacher.id}>
            <div className="home-teacher-monogram" aria-hidden="true">
              {teacher.displayName
                .split(/\s+/)
                .slice(0, 2)
                .map((part) => part[0])
                .join("")}
            </div>
            <div>
              <span className="home-teacher-subject">{teacher.subject}</span>
              <h3>{teacher.displayName}</h3>
              <p>{teacher.bio}</p>
            </div>
          </article>
        ))}
      </div>
    </section>
  );
}

export function TuitionOverview({ courses }: { courses: Course[] }) {
  if (!courses.length) return null;
  const minimum = Math.min(...courses.map((course) => course.pricePerLesson));
  const format = (n: number) => n.toLocaleString("uk-UA");
  return (
    <section className="section home-tuition" aria-labelledby="tuition-title">
      <h2 id="tuition-title">Вартість навчання</h2>
      <div>
        <span>Місяць із 8 занять</span>
        <strong>від {format(monthlyCoursePrice(minimum))} грн</strong>
      </div>
      <div>
        <span>Одне заняття</span>
        <strong>від {format(minimum)} грн</strong>
      </div>
      <a className="button secondary" href="/courses">
        Обрати курс
      </a>
    </section>
  );
}

function GeometryArt({ question = false }: { question?: boolean }) {
  return (
    <svg
      className="geometry-art"
      viewBox="0 0 400 330"
      fill="none"
      aria-hidden="true"
    >
      <circle cx="200" cy="165" r="135" fill="white" fillOpacity=".65" />
      <circle cx="315" cy="70" r="23" fill="#EEF2FF" />
      <path
        d="M304 70h22m-11-11v22"
        stroke="#4F46E5"
        strokeWidth="3"
        strokeLinecap="round"
      />
      {question ? (
        <>
          <rect
            x="64"
            y="70"
            width="250"
            height="170"
            rx="30"
            fill="white"
            stroke="#E9C5D5"
            strokeWidth="2"
          />
          <path
            d="m110 240-16 32 65-32"
            fill="white"
            stroke="#E9C5D5"
            strokeWidth="2"
          />
          <text
            x="188"
            y="193"
            textAnchor="middle"
            fill="#BD205E"
            fontFamily="Unbounded, sans-serif"
            fontSize="112"
            fontWeight="700"
          >
            ?
          </text>
          <circle cx="310" cy="252" r="35" fill="#FDF2F6" />
          <path
            d="m296 253 10 10 18-23"
            stroke="#BD205E"
            strokeWidth="3"
            strokeLinecap="round"
            strokeLinejoin="round"
          />
        </>
      ) : (
        <>
          <path
            d="M75 250V70l240 180H75Z"
            fill="#FDF2F6"
            stroke="#BD205E"
            strokeWidth="3"
            strokeLinejoin="round"
          />
          <path d="M75 229h21v21" stroke="#BD205E" strokeWidth="2" />
          <text
            x="48"
            y="170"
            fill="#141416"
            fontSize="23"
            fontFamily="Golos Text, sans-serif"
          >
            3
          </text>
          <text
            x="187"
            y="281"
            fill="#141416"
            fontSize="23"
            fontFamily="Golos Text, sans-serif"
          >
            4
          </text>
          <text
            x="217"
            y="139"
            fill="#141416"
            fontSize="23"
            fontFamily="Golos Text, sans-serif"
          >
            5
          </text>
          <rect x="107" y="12" width="190" height="45" rx="12" fill="white" />
          <text
            x="202"
            y="42"
            textAnchor="middle"
            fill="#141416"
            fontSize="24"
            fontFamily="Golos Text, sans-serif"
          >
            3² + 4² = 5²
          </text>
        </>
      )}
    </svg>
  );
}

export function PracticeInvitation() {
  return (
    <section
      className="section home-practice-invitation"
      aria-labelledby="practice-invitation-title"
    >
      <div>
        <span className="home-kicker">Спробуйте без реєстрації</span>
        <h2 id="practice-invitation-title">Почніть з однієї задачі</h2>
        <p>
          П’ять коротких завдань допоможуть познайомитися з математикою у своєму
          темпі. А діагностика в акаунті підкаже, з якого рівня починати
          навчання.
        </p>
        <div className="home-practice-actions">
          <a className="button primary" href="/practice">
            Спробувати 5 завдань
          </a>
          <span>Безкоштовно · без створення акаунта</span>
        </div>
      </div>
      <GeometryArt />
    </section>
  );
}

export function LandingFaq() {
  const questions = [
    [
      "З яким рівнем можна почати?",
      "Почати можна з базових тем. Діагностика визначить ваш поточний рівень і допоможе знайти мінігрупу з близькими знаннями.",
    ],
    [
      "Як проходить навчання?",
      "Викладач пояснює тему, розбирає приклади та дає завдання для практики. Розклад, матеріали, домашні роботи й коментарі зберігаються у вашому кабінеті.",
    ],
    [
      "Скільки учнів у групі?",
      "У мінігрупі навчається від 3 до 5 учнів. Під час підбору враховуємо вік, рейтинг знань і зручний розклад.",
    ],
    [
      "Де подивитися вартість і розклад?",
      "Актуальні ціни й доступний час є в каталозі курсів. Місячна сума на картці розрахована для 8 занять.",
    ],
    [
      "Чим діагностика відрізняється від щоденного тесту?",
      "Діагностика визначає рейтинг знань для підбору групи. Щоденний тест — одна задача для регулярної практики та серії активних днів; рейтинг від нього не змінюється.",
    ],
    [
      "Як записати дитину до 16 років?",
      "Учень реєструється та вказує email батьків. Хтось із батьків створює акаунт із цією адресою, підтверджує зв’язок із дитиною та виконує оплату у своєму кабінеті.",
    ],
    [
      "Де поставити своє запитання?",
      "Увійдіть в акаунт і відкрийте розділ «Підтримка». Там можна створити звернення та переглянути відповідь у тому самому діалозі.",
    ],
  ];
  return (
    <section
      className="section home-faq"
      id="faq"
      aria-labelledby="home-faq-title"
    >
      <div className="home-faq-art">
        <GeometryArt question />
        <span>Розбираємося разом</span>
        <p>
          Можна запитати. Можна помилитися.
          <br />
          Можна спробувати ще раз.
        </p>
      </div>
      <div className="home-faq-content">
        <h2 id="home-faq-title">Поширені запитання</h2>
        <div className="home-faq-list">
          {questions.map(([question, answer]) => (
            <details key={question}>
              <summary>
                <span>{question}</span>
                <svg
                  viewBox="0 0 24 24"
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                  aria-hidden="true"
                >
                  <path d="m6 9 6 6 6-6" />
                </svg>
              </summary>
              <p>{answer}</p>
            </details>
          ))}
        </div>
      </div>
    </section>
  );
}

export function ContactReservation() {
  return (
    <section
      className="section home-contact"
      id="contact"
      aria-labelledby="home-contact-title"
    >
      <h2 id="home-contact-title">Як з нами зв’язатися?</h2>
      <div
        className="home-contact-reserved"
        aria-label="Місце для контактної інформації"
      />
    </section>
  );
}
