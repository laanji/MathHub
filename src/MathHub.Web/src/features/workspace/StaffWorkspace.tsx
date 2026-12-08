import { SchoolTeaching, SchoolManagement } from "./SchoolStaff";
import { CourseEditor as CourseForm } from "./CourseEditor";
import { CohortSettings } from "./CohortSettings";
import { useState } from "react";
import { api } from "../../lib/api";
import {
  date,
  state,
  useResource,
  Messages,
  Form,
  Field,
  FileDownload,
  type Lesson,
  type Homework,
  type Submission,
} from "./Workspace";
type Group = {
  id: string;
  courseTitle?: string;
  slot: string;
  ageCohort: string;
  activeCount?: number;
  capacity?: number;
  teacherId: string | null;
  archived: boolean;
};
type Member = {
  groupId: string;
  studentId: string;
  displayName: string;
  mathScore: number;
};
export function TeachingPage() {
  const r = useResource<{
    groups: Group[];
    lessons: Lesson[];
    homework: Homework[];
    members: Member[];
    submissions: Submission[];
    attendance: { lessonId: string; studentId: string; present: boolean }[];
  }>("/teacher/overview");
  return (
    <>
      <SchoolTeaching />
      <Messages {...r} />
      {r.data && (
        <>
          <section className="workspace-summary">
            <h2>Навчання, яке має продовження</h2>
            <p>
              {r.data.groups.length} груп · {r.data.lessons.length} занять ·{" "}
              {r.data.submissions.filter((s) => s.grade === null).length} робіт
              очікують перевірки
            </p>
          </section>
          <details className="panel">
            <summary>Запланувати заняття</summary>
            <LessonForm
              groups={r.data.groups}
              busy={r.busy}
              save={(body) =>
                void r.run(() => api("/teacher/lessons", "POST", body))
              }
            />
          </details>
          {!r.data.groups.length && (
            <p className="empty-state">
              Адміністратор має призначити вам групу. Після цього можна
              створювати заняття.
            </p>
          )}
          <h2>Мої групи</h2>
          <div className="lesson-grid">
            {r.data.groups.map((g) => (
              <article className="panel" key={g.id}>
                <h3>{g.slot}</h3>
                <p>
                  Когорта {g.ageCohort} ·{" "}
                  {g.archived ? "архів" : "активна група"}
                </p>
                {r.data?.members
                  .filter((m) => m.groupId === g.id)
                  .map((m) => (
                    <p key={m.studentId}>
                      {m.displayName} — рейтинг знань {m.mathScore}
                    </p>
                  ))}
              </article>
            ))}
          </div>
          <h2>Розклад і журнал</h2>
          {r.data.lessons.map((l) => (
            <article className="panel lesson-editor" key={l.id}>
              <span className="status">{state[l.status]}</span>
              <h3>{l.title}</h3>
              <p>
                {date(l.startsAt)} · {l.durationMinutes} хв
              </p>
              {l.location && <p>Місце заняття: {l.location}</p>}
              {l.meetingUrl && (
                <a href={l.meetingUrl} target="_blank" rel="noreferrer">
                  Відкрити конференцію
                </a>
              )}
              {l.status === "Scheduled" && (
                <details>
                  <summary>Змінити дату або посилання</summary>
                  <LessonForm
                    groups={r.data!.groups.filter((g) => g.id === l.groupId)}
                    lesson={l}
                    busy={r.busy}
                    save={(body) =>
                      void r.run(() =>
                        api("/teacher/lessons/" + l.id, "PUT", body),
                      )
                    }
                  />
                </details>
              )}
              {l.status !== "Cancelled" && (
                <>
                  <details>
                    <summary>Відвідуваність і списання</summary>
                    <p>
                      Присутність списує зафіксовану вартість одного заняття.
                      Повторна відмітка не створює другого списання.
                    </p>
                    {r.data?.members
                      .filter((m) => m.groupId === l.groupId)
                      .map((m) => {
                        const recorded = r.data?.attendance.find(
                          (a) =>
                            a.lessonId === l.id && a.studentId === m.studentId,
                        );
                        return (
                          <div className="attendance-row" key={m.studentId}>
                            <span>{m.displayName}</span>
                            {recorded ? (
                              <b>
                                {recorded.present
                                  ? "Присутній / присутня"
                                  : "Відсутній / відсутня"}
                              </b>
                            ) : (
                              <div className="page-actions">
                                {[true, false].map((p) => (
                                  <button
                                    className="button secondary"
                                    key={String(p)}
                                    disabled={
                                      r.busy ||
                                      new Date(l.startsAt) > new Date()
                                    }
                                    onClick={() =>
                                      void r.run(() =>
                                        api(
                                          "/teacher/lessons/" +
                                            l.id +
                                            "/attendance",
                                          "POST",
                                          {
                                            studentId: m.studentId,
                                            present: p,
                                          },
                                        ),
                                      )
                                    }
                                  >
                                    {p ? "Присутність" : "Відсутність"}
                                  </button>
                                ))}
                              </div>
                            )}
                          </div>
                        );
                      })}
                  </details>
                  <details>
                    <summary>Створити домашнє завдання</summary>
                    <Form
                      busy={r.busy}
                      label="Опублікувати завдання"
                      onSubmit={(f) =>
                        void r.run(() =>
                          api(
                            "/teacher/lessons/" + l.id + "/homework",
                            "POST",
                            {
                              title: f.get("title"),
                              description: f.get("description"),
                              dueAt: new Date(
                                String(f.get("dueAt")),
                              ).toISOString(),
                              materialUrl: f.get("materialUrl"),
                            },
                          ),
                        )
                      }
                    >
                      <Field label="Назва" name="title" />
                      <label>
                        Опис
                        <textarea
                          name="description"
                          required
                          maxLength={6000}
                        />
                      </label>
                      <Field
                        label="Термін здачі (місцевий час комп’ютера)"
                        name="dueAt"
                        type="datetime-local"
                      />
                      <Field
                        label="Посилання на матеріал, HTTPS (необов’язково)"
                        name="materialUrl"
                        type="url"
                        required={false}
                      />
                    </Form>
                  </details>
                  <details>
                    <summary>Запис проведеного заняття</summary>
                    <Form
                      busy={r.busy}
                      onSubmit={(f) =>
                        void r.run(() =>
                          api(
                            "/teacher/lessons/" + l.id + "/recording",
                            "PUT",
                            { text: f.get("url") },
                          ),
                        )
                      }
                    >
                      <Field
                        label="Посилання HTTPS"
                        name="url"
                        type="url"
                        value={l.recordingUrl}
                      />
                    </Form>
                  </details>
                  <details>
                    <summary>Скасувати заняття</summary>
                    <p>
                      Учні отримають сповіщення. Якщо вартість уже списано, вона
                      повернеться на навчальний баланс.
                    </p>
                    <button
                      className="button secondary"
                      disabled={r.busy}
                      onClick={() =>
                        void r.run(
                          () =>
                            api("/teacher/lessons/" + l.id + "/cancel", "POST"),
                          "Заняття скасовано.",
                        )
                      }
                    >
                      Підтвердити скасування
                    </button>
                  </details>
                </>
              )}
            </article>
          ))}
          <h2>Роботи учнів</h2>
          {!r.data.submissions.length && (
            <p className="empty-state">
              Нові здачі домашніх завдань з’являться тут.
            </p>
          )}
          {r.data.submissions.map((s) => (
            <article className="panel" key={s.id}>
              <span className="status">{state[s.status]}</span>
              <h3>
                {r.data?.homework.find((h) => h.id === s.homeworkId)?.title}
              </h3>
              <p>
                {
                  r.data?.members.find((m) => m.studentId === s.studentId)
                    ?.displayName
                }{" "}
                · {date(s.submittedAt)}
              </p>
              <p className="preserve-lines">{s.text}</p>
              {s.fileId && <FileDownload id={s.fileId} />}
              <Form
                busy={r.busy}
                label="Зберегти оцінку"
                onSubmit={(f) =>
                  void r.run(() =>
                    api("/teacher/submissions/" + s.id + "/grade", "PUT", {
                      grade: Number(f.get("grade")),
                      feedback: f.get("feedback"),
                    }),
                  )
                }
              >
                <Field
                  label="Оцінка 1–100"
                  name="grade"
                  type="number"
                  value={s.grade ?? undefined}
                />
                <label>
                  Коментар
                  <textarea
                    name="feedback"
                    defaultValue={s.feedback}
                    maxLength={3000}
                  />
                </label>
              </Form>
            </article>
          ))}
        </>
      )}
    </>
  );
}
function LessonForm({
  groups,
  lesson,
  busy,
  save,
}: {
  groups: Group[];
  lesson?: Lesson;
  busy: boolean;
  save: (r: unknown) => void;
}) {
  return (
    <Form
      busy={busy}
      onSubmit={(f) =>
        save({
          groupId: f.get("group"),
          title: f.get("title"),
          startsAt: new Date(String(f.get("startsAt"))).toISOString(),
          durationMinutes: Number(f.get("duration")),
          meetingUrl: f.get("url"),
        })
      }
    >
      <label>
        Група
        <select name="group" defaultValue={lesson?.groupId} required>
          <option value="">Оберіть групу</option>
          {groups
            .filter((g) => !g.archived)
            .map((g) => (
              <option key={g.id} value={g.id}>
                {g.ageCohort} · {g.slot} · {g.id.slice(0, 8)}
              </option>
            ))}
        </select>
      </label>
      <Field label="Тема заняття" name="title" value={lesson?.title} />
      <Field
        label="Початок (місцевий час комп’ютера)"
        name="startsAt"
        type="datetime-local"
      />
      <Field
        label="Тривалість, хв (15–180)"
        name="duration"
        type="number"
        value={lesson?.durationMinutes ?? 60}
      />
      <Field
        label="Посилання на конференцію HTTPS (для онлайн)"
        name="url"
        type="url"
        value={lesson?.meetingUrl}
        required={false}
      />
    </Form>
  );
}
type Teacher = {
  id: string;
  displayName: string;
  subject: string;
  userId: string | null;
  active: boolean;
  verified: boolean;
  qualification: string;
};
type Course = {
  id: string;
  title: string;
  description: string;
  context: string;
  pricePerLesson: number;
  slotsJson: string;
  active: boolean;
};
function TeacherAssignmentForm({
  group,
  teachers,
  busy,
  save,
  invite,
}: {
  group: Group;
  teachers: Teacher[];
  busy: boolean;
  save: (body: { teacherId: string }) => void;
  invite: (teacherId: string) => void;
}) {
  const eligible = teachers.filter((t) => t.active && t.verified);
  const [teacherId, setTeacherId] = useState(group.teacherId ?? "");
  const selected = eligible.find((t) => t.id === teacherId);
  if (!eligible.length)
    return (
      <p className="empty-state">
        Немає активних підтверджених профілів. Додайте та перевірте викладача в
        розділі «Викладачі».
      </p>
    );
  return (
    <Form
      busy={busy}
      label="Призначити викладача"
      submitDisabled={!selected}
      onSubmit={() => {
        if (selected) save({ teacherId: selected.id });
      }}
    >
      <label>
        Викладач
        <select
          name="teacher"
          required
          value={selected?.id ?? ""}
          onChange={(e) => setTeacherId(e.target.value)}
        >
          <option value="">Оберіть викладача</option>
          {eligible.map((t) => (
            <option value={t.id} key={t.id}>
              {t.displayName}
            </option>
          ))}
        </select>
      </label>
      {selected && !selected.userId && (
        <p className="form-help">
          Цей профіль можна призначити групі. Щоб викладач працював у своєму
          кабінеті,{" "}
          <button
            className="text-button"
            type="button"
            onClick={() => invite(selected.id)}
          >
            надішліть запрошення
          </button>
          .
        </p>
      )}
    </Form>
  );
}
export function ManagementPage() {
  const r = useResource<{
    teachers: Teacher[];
    courses: Course[];
    groups: Group[];
  }>("/management/overview");
  const [section, setSection] = useState("groups");
  const [search, setSearch] = useState("");
  const [invitationProfile, setInvitationProfile] = useState("");
  return (
    <>
      <p className="management-description">
        Керуйте курсами, призначайте викладачів групам і запрошуйте працівників.
        Звернення користувачів — у <a href="/support">підтримці</a>, історія
        змін — у <a href="/audit">журналі дій</a>.
      </p>
      <Messages {...r} />
      <div className="tabs management-tabs">
        {[
          ["groups", "Групи"],
          ["teachers", "Викладачі"],
          ["courses", "Курси"],
          ["settings", "Правила й перевірки"],
        ].map(([id, label]) => (
          <button
            key={id}
            className={section === id ? "selected" : ""}
            onClick={() => setSection(id)}
          >
            {label}
          </button>
        ))}
      </div>
      {r.data && (
        <>
          {section === "settings" && (
            <>
              <CohortSettings />
              <SchoolManagement />
            </>
          )}
          {section === "groups" && (
            <>
              <h2>Групи й призначення викладачів</h2>
              <div className="catalog-filters">
                <input
                  aria-label="Знайти групу"
                  placeholder="Назва курсу, час або номер групи"
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                />
              </div>
              {r.data.groups
                .filter((g) =>
                  (g.courseTitle + " " + g.slot + " " + g.id)
                    .toLowerCase()
                    .includes(search.toLowerCase()),
                )
                .map((g) => (
                  <details className="panel management-group" key={g.id}>
                    <summary>
                      {g.courseTitle} · {g.ageCohort} · {g.activeCount}/
                      {g.capacity ?? 5} учнів
                    </summary>
                    <p>
                      {g.ageCohort} · {g.slot} · {g.activeCount} підтверджених
                      учнів
                    </p>
                    <p>
                      Група {g.id.slice(0, 8)} ·{" "}
                      {g.archived ? "архів" : "активна"}
                    </p>
                    {!g.archived && (
                      <>
                        <TeacherAssignmentForm
                          key={g.id + ":" + (g.teacherId ?? "")}
                          group={g}
                          teachers={r.data!.teachers}
                          busy={r.busy}
                          save={(body) =>
                            void r.run(
                              () =>
                                api(
                                  "/management/groups/" + g.id + "/teacher",
                                  "PUT",
                                  body,
                                ),
                              "Викладача призначено.",
                            )
                          }
                          invite={(id) => {
                            setInvitationProfile(id);
                            setSection("teachers");
                          }}
                        />
                        <details>
                          <summary>Завершити групу</summary>
                          <button
                            className="button secondary"
                            disabled={r.busy}
                            onClick={() =>
                              void r.run(() =>
                                api(
                                  "/management/groups/" + g.id + "/archive",
                                  "POST",
                                ),
                              )
                            }
                          >
                            Архівувати після завершення занять
                          </button>
                        </details>
                      </>
                    )}
                  </details>
                ))}
            </>
          )}
          {section === "teachers" && (
            <>
              <details className="panel" open={!!invitationProfile}>
                <summary>Запросити викладача або консультанта</summary>
                <p>
                  Створіть одноразове посилання для активації акаунта. Пароль
                  встановлює власник акаунта за посиланням.
                </p>
                <Form
                  busy={r.busy}
                  label="Створити запрошення"
                  onSubmit={(f) =>
                    void r.run(() =>
                      api("/management/invitations", "POST", {
                        email: f.get("email"),
                        displayName: f.get("name"),
                        subject: f.get("subject"),
                        profileId: f.get("profile") || null,
                        role: f.get("role"),
                      }),
                    )
                  }
                >
                  <Field
                    key={invitationProfile}
                    label="Прізвище, ім’я та по батькові"
                    name="name"
                    value={
                      r.data?.teachers.find((t) => t.id === invitationProfile)
                        ?.displayName ?? ""
                    }
                  />
                  <Field label="Email" name="email" type="email" />
                  <Field
                    label="Спеціалізація"
                    name="subject"
                    value="Математика"
                  />
                  <label>
                    Роль
                    <select name="role">
                      <option value="Teacher">Викладач</option>
                      <option value="Support">Консультант підтримки</option>
                    </select>
                  </label>
                  <label>
                    Прив’язати до наявного профілю (лише викладач)
                    <select
                      name="profile"
                      value={invitationProfile}
                      onChange={(e) => setInvitationProfile(e.target.value)}
                    >
                      <option value="">Новий профіль</option>
                      {r.data?.teachers
                        .filter((t) => !t.userId)
                        .map((t) => (
                          <option value={t.id} key={t.id}>
                            {t.displayName}
                          </option>
                        ))}
                    </select>
                  </label>
                </Form>
              </details>
              {r.data.teachers.map((t) => (
                <article className="panel" key={t.id}>
                  <h3>{t.displayName}</h3>
                  <p>
                    {t.subject} ·{" "}
                    {t.verified ? "перевірено" : "очікує перевірки"} ·{" "}
                    {t.active ? "активний" : "деактивовано"}
                  </p>
                  <p>
                    {t.userId
                      ? "Акаунт прив’язано"
                      : "Публічний профіль ще без акаунта: створіть запрошення вище."}
                  </p>
                  <Form
                    busy={r.busy}
                    onSubmit={(f) =>
                      void r.run(() =>
                        api("/management/teachers/" + t.id, "PUT", {
                          qualification: f.get("qualification"),
                          verified: f.get("verified") === "on",
                          active: f.get("active") === "on",
                        }),
                      )
                    }
                  >
                    <label>
                      Перевірені відомості про кваліфікацію
                      <textarea
                        name="qualification"
                        defaultValue={t.qualification}
                        maxLength={3000}
                      />
                    </label>
                    <label className="check-label">
                      <input
                        type="checkbox"
                        name="verified"
                        defaultChecked={t.verified}
                      />
                      Профіль верифіковано
                    </label>
                    <label className="check-label">
                      <input
                        type="checkbox"
                        name="active"
                        defaultChecked={t.active}
                      />
                      Акаунт активний
                    </label>
                  </Form>
                </article>
              ))}
            </>
          )}
          {section === "courses" && (
            <>
              <details className="panel">
                <summary>Створити курс</summary>
                <CourseForm
                  busy={r.busy}
                  save={(body) =>
                    void r.run(() => api("/management/courses", "POST", body))
                  }
                />
              </details>
              {r.data.courses.map((c) => (
                <details className="panel" key={c.id}>
                  <summary>
                    {c.title} · {c.pricePerLesson} грн ·{" "}
                    {c.active ? "активний" : "прихований"}
                  </summary>
                  <p>Зміна ціни не змінює вартість уже оформлених записів.</p>
                  <CourseForm
                    course={c}
                    busy={r.busy}
                    save={(body) =>
                      void r.run(() =>
                        api("/management/courses/" + c.id, "PUT", body),
                      )
                    }
                  />
                </details>
              ))}
            </>
          )}
        </>
      )}
    </>
  );
}
const auditActionLabels: Record<string, string> = {
  "account.login": "Вхід в акаунт",
  "account.refresh": "Оновлення сесії",
  "account.verify": "Підтвердження email",
  "account.reset": "Відновлення пароля",
  "account.password": "Зміна пароля",
  "account.invite": "Запрошення працівника",
  "teacher.verify": "Перевірка профілю викладача",
  "group.teacher": "Призначення викладача",
  "group.archive": "Архівування групи",
  "group.extended-consent": "Згода на розширений підбір групи",
  "course.save": "Збереження курсу",
  "enrollment.confirm": "Підтвердження запису",
  "lesson.create": "Створення заняття",
  "lesson.update": "Зміна заняття",
  "lesson.cancel": "Скасування заняття",
  "attendance.mark": "Відмітка відвідування",
  "homework.create": "Створення домашньої роботи",
  "homework.grade": "Оцінювання домашньої роботи",
  "wallet.topup": "Поповнення балансу",
};
export function AuditPage() {
  const r = useResource<
    {
      id: string;
      actorId: string;
      action: string;
      targetId: string;
      createdAt: string;
    }[]
  >("/management/audit");
  return (
    <>
      <Messages {...r} />
      <p>
        Журнал критичних дій. Редагування та видалення через інтерфейс не
        передбачені.
      </p>
      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              <th>Дата</th>
              <th>Дія</th>
              <th>Виконавець</th>
              <th>Об’єкт</th>
            </tr>
          </thead>
          <tbody>
            {r.data?.map((a) => (
              <tr key={a.id}>
                <td>{date(a.createdAt)}</td>
                <td title={a.action}>
                  {auditActionLabels[a.action] ?? a.action}
                </td>
                <td>{a.actorId.slice(0, 8)}</td>
                <td>{a.targetId.slice(0, 8)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  );
}
