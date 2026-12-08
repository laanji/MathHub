import { api } from "../../lib/api";
import { CourseEditor, type EditableCourse } from "./CourseEditor";
import {
  date,
  Field,
  FileDownload,
  Form,
  Messages,
  useResource,
} from "./Workspace";

type TeacherProfile = {
  id: string;
  displayName: string;
  verified: boolean;
  experience: string;
  individualPrice: number;
  rankCodesJson: string;
  availabilityJson: string;
};
const rankLabels = {
  S: "Початковий",
  E: "Базовий",
  I: "Середній",
  A: "Просунутий",
  P: "Професійний",
  M: "Майстерний",
};
export function TeacherDetailsForm({
  teacher,
  busy,
  save,
  administrator = false,
}: {
  teacher: TeacherProfile;
  busy: boolean;
  save: (body: unknown) => void;
  administrator?: boolean;
}) {
  const ranks: string[] = JSON.parse(teacher.rankCodesJson);
  return (
    <Form
      busy={busy}
      onSubmit={(f) =>
        save({
          experience: f.get("experience"),
          individualPrice: Number(f.get("price")),
          ranks: administrator ? f.getAll("rank") : ranks,
          slots: String(f.get("slots"))
            .split("\n")
            .map((s) => s.trim())
            .filter(Boolean),
        })
      }
    >
      <Field
        label="Досвід і кваліфікація"
        name="experience"
        value={teacher.experience}
      />
      <label>
        Індивідуальне заняття, грн
        <input
          type="number"
          name="price"
          required
          min="1"
          max="100000"
          step="0.01"
          defaultValue={teacher.individualPrice}
        />
      </label>
      {administrator && (
        <fieldset>
          <legend>Ранги спеціалізації</legend>
          <div className="school-checkboxes">
            {Object.entries(rankLabels).map(([code, name]) => (
              <label className="check-label" key={code}>
                <input
                  type="checkbox"
                  name="rank"
                  value={code}
                  defaultChecked={ranks.includes(code)}
                />
                {name}
              </label>
            ))}
          </div>
        </fieldset>
      )}
      <label>
        Доступні часові слоти (кожен із нового рядка)
        <textarea
          name="slots"
          defaultValue={JSON.parse(teacher.availabilityJson).join("\n")}
        />
      </label>
    </Form>
  );
}

export function SchoolTeaching() {
  const r = useResource<{
    teacher: TeacherProfile;
    courses: EditableCourse[];
    modules: { id: string; title: string; status: string; endsAt: string }[];
    documents: {
      id: string;
      uploadId: string;
      title: string;
      status: string;
      decision: string;
    }[];
  }>("/school/teacher/overview");
  const groups = useResource<{
    groups: {
      id: string;
      slot: string;
      ageCohort: string;
      archived: boolean;
    }[];
  }>("/teacher/overview");
  async function document(f: FormData) {
    const file = f.get("file") as File;
    if (!file?.size || file.size > 10 * 1024 * 1024)
      throw new Error("Оберіть документ розміром до 10 МБ.");
    const base64 = await new Promise<string>((resolve, reject) => {
      const reader = new FileReader();
      reader.onerror = () => reject(new Error("Не вдалося прочитати файл."));
      reader.onload = () => resolve(String(reader.result).split(",")[1]);
      reader.readAsDataURL(file);
    });
    const uploaded = await api<{ id: string }>("/learning/files", "POST", {
      name: file.name,
      base64,
    });
    await api("/school/teacher/documents", "POST", {
      uploadId: uploaded.id,
      title: f.get("title"),
    });
  }
  return (
    <section className="school-teaching">
      <h2>Модулі, курси та кваліфікація</h2>
      <Messages {...r} />
      {r.data && (
        <>
          {!r.data.teacher.verified && (
            <p className="notice">
              Завантажте документи кваліфікації. Адміністратор перевірить їх і
              відкриє доступ до викладання.
            </p>
          )}
          <details className="panel">
            <summary>Мій профіль і доступний час</summary>
            <TeacherDetailsForm
              teacher={r.data.teacher}
              busy={r.busy}
              save={(body) =>
                void r.run(() => api("/school/teacher/profile", "PUT", body))
              }
            />
          </details>
          <details className="panel">
            <summary>Документи кваліфікації</summary>
            <Form
              busy={r.busy}
              label="Надіслати на перевірку"
              onSubmit={(f) => void r.run(() => document(f))}
            >
              <Field label="Назва документа" name="title" />
              <label>
                Документ (PDF, PNG, JPEG, DOCX, до 10 МБ)
                <input
                  type="file"
                  name="file"
                  accept=".pdf,.png,.jpg,.jpeg,.docx"
                  required
                />
              </label>
            </Form>
            {r.data.documents.map((d) => (
              <article key={d.id}>
                <h3>{d.title}</h3>
                <p>
                  {d.status === "Accepted"
                    ? "Підтверджено"
                    : d.status === "Rejected"
                      ? "Відхилено"
                      : "На перевірці"}
                  {d.decision && `: ${d.decision}`}
                </p>
                <FileDownload id={d.uploadId} />
              </article>
            ))}
          </details>
          {r.data.teacher.verified && (
            <>
              <details className="panel">
                <summary>Відкрити навчальний модуль</summary>
                <p>
                  Модуль триває 60–93 доби. Після завершення викладач відкриває
                  учням підсумковий тест.
                </p>
                <Form
                  busy={r.busy}
                  label="Створити модуль"
                  onSubmit={(f) =>
                    void r.run(() =>
                      api("/school/teacher/modules", "POST", {
                        groupId: f.get("group"),
                        title: f.get("title"),
                        startsAt: new Date(
                          String(f.get("start")),
                        ).toISOString(),
                        endsAt: new Date(String(f.get("end"))).toISOString(),
                      }),
                    )
                  }
                >
                  <label>
                    Група
                    <select name="group" required>
                      <option value="">Оберіть групу</option>
                      {groups.data?.groups
                        .filter((g) => !g.archived)
                        .map((g) => (
                          <option value={g.id} key={g.id}>
                            {g.ageCohort} · {g.slot}
                          </option>
                        ))}
                    </select>
                  </label>
                  <Field label="Назва модуля" name="title" />
                  <Field label="Початок" name="start" type="datetime-local" />
                  <Field label="Завершення" name="end" type="datetime-local" />
                </Form>
              </details>
              {r.data.modules.map((m) => (
                <article className="panel" key={m.id}>
                  <h3>{m.title}</h3>
                  <p>
                    {m.status === "Closed"
                      ? "Завершено — підсумковий тест відкритий"
                      : `Навчання до ${date(m.endsAt)}`}
                  </p>
                  {m.status === "Open" && (
                    <button
                      className="button secondary"
                      disabled={
                        r.busy || new Date(m.endsAt).getTime() > Date.now()
                      }
                      onClick={() =>
                        void r.run(() =>
                          api(`/school/teacher/modules/${m.id}/close`, "POST"),
                        )
                      }
                    >
                      Завершити модуль і відкрити тест
                    </button>
                  )}
                </article>
              ))}
              <details className="panel">
                <summary>Мої курси</summary>
                {!r.data.courses.length && (
                  <p>Адміністратор ще не призначив вам курсів.</p>
                )}
                {r.data.courses.map((c) => (
                  <details key={c.id}>
                    <summary>{c.title}</summary>
                    <CourseEditor
                      course={c}
                      own
                      busy={r.busy}
                      save={(body) =>
                        void r.run(() =>
                          api(`/school/teacher/courses/${c.id}`, "PUT", body),
                        )
                      }
                    />
                  </details>
                ))}
              </details>
            </>
          )}
        </>
      )}
    </section>
  );
}

type Management = {
  settings: { version: number; retakeDays: number; reservationMinutes: number };
  cohorts: { id: string; name: string }[];
  members: { id: string; name: string; groupId: string; courseId: string }[];
  reviews: {
    id: string;
    teacherId: string;
    text: string;
    rating: number;
    hidden: boolean;
  }[];
  documents: {
    id: string;
    uploadId: string;
    title: string;
    teacher: string;
    status: string;
    decision: string;
  }[];
};
type Directory = {
  courses: { id: string; title: string }[];
  groups: {
    id: string;
    courseId: string;
    courseTitle: string;
    ageCohort: string;
    slot: string;
    archived: boolean;
  }[];
  teachers: (TeacherProfile & { active: boolean })[];
};
export function SchoolManagement() {
  const r = useResource<Management>("/school/management/overview");
  const directory = useResource<Directory>("/management/overview");
  return (
    <section className="school-management">
      <h2>Правила, склад груп і модерація</h2>
      <Messages error={r.error || directory.error} notice={r.notice} />
      {r.data && directory.data && (
        <>
          <details className="panel">
            <summary>Повторна діагностика й тривалість резерву</summary>
            <Form
              key={r.data.settings.version}
              busy={r.busy}
              onSubmit={(f) =>
                void r.run(() =>
                  api("/school/management/settings", "PUT", {
                    version: r.data?.settings.version,
                    retakeDays: Number(f.get("retake")),
                    reservationMinutes: Number(f.get("reserve")),
                  }),
                )
              }
            >
              <Field
                label="Повторна діагностика через діб (1–365)"
                name="retake"
                type="number"
                value={r.data.settings.retakeDays}
              />
              <Field
                label="Резерв місця, хвилин (1–120)"
                name="reserve"
                type="number"
                value={r.data.settings.reservationMinutes}
              />
            </Form>
          </details>
          <details className="panel">
            <summary>Перевести учня в іншу групу</summary>
            <p>
              Перевіряються курс, вік, місця та різниця рейтингу. Перехід
              зберігає історію та блокується при перетині занять з іншими
              курсами.
            </p>
            <Form
              busy={r.busy}
              label="Перевести учня"
              onSubmit={(f) =>
                void r.run(() =>
                  api("/school/groups/transfer", "POST", {
                    enrollmentId: f.get("enrollment"),
                    targetGroupId: f.get("target"),
                  }),
                )
              }
            >
              <label>
                Чинний запис
                <select required name="enrollment">
                  <option value="">Оберіть учня</option>
                  {r.data.members.map((m) => (
                    <option key={m.id} value={m.id}>
                      {m.name} ·{" "}
                      {
                        directory.data?.courses.find((c) => c.id === m.courseId)
                          ?.title
                      }{" "}
                      ·{" "}
                      {
                        directory.data?.groups.find((g) => g.id === m.groupId)
                          ?.slot
                      }
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Цільова група
                <select required name="target">
                  <option value="">Оберіть групу того самого курсу</option>
                  {directory.data.groups
                    .filter((g) => !g.archived)
                    .map((g) => (
                      <option key={g.id} value={g.id}>
                        {g.courseTitle} · {g.ageCohort} · {g.slot}
                      </option>
                    ))}
                </select>
              </label>
            </Form>
          </details>
          <details className="panel">
            <summary>Відкрити резервну групу або слот</summary>
            <Form
              busy={r.busy}
              label="Відкрити слот"
              onSubmit={(f) =>
                void r.run(() =>
                  api("/school/management/slots", "POST", {
                    courseId: f.get("course"),
                    cohortDefinitionId: f.get("cohort"),
                    slot: f.get("slot"),
                    teacherId: f.get("teacher") || null,
                  }),
                )
              }
            >
              <label>
                Курс
                <select name="course" required>
                  <option value="">Оберіть курс</option>
                  {directory.data.courses.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.title}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Вікова когорта
                <select name="cohort" required>
                  {r.data.cohorts.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </label>
              <Field label="Часовий слот" name="slot" />
              <label>
                Викладач
                <select name="teacher">
                  <option value="">Призначити пізніше</option>
                  {directory.data.teachers
                    .filter((t) => t.verified && t.active)
                    .map((t) => (
                      <option key={t.id} value={t.id}>
                        {t.displayName}
                      </option>
                    ))}
                </select>
              </label>
            </Form>
          </details>
          <details className="panel">
            <summary>Спеціалізація та тарифи викладачів</summary>
            {directory.data.teachers.map((t) => (
              <details key={t.id}>
                <summary>{t.displayName}</summary>
                <TeacherDetailsForm
                  teacher={t}
                  administrator
                  busy={r.busy}
                  save={(body) =>
                    void r.run(() =>
                      api(
                        `/school/management/teachers/${t.id}/profile`,
                        "PUT",
                        body,
                      ),
                    )
                  }
                />
              </details>
            ))}
          </details>
          <details className="panel">
            <summary>
              Перевірка документів кваліфікації (
              {r.data.documents.filter((d) => d.status === "Pending").length})
            </summary>
            {r.data.documents.map((d) => (
              <article className="school-document" key={d.id}>
                <h3>
                  {d.teacher} — {d.title}
                </h3>
                <p>
                  {d.status === "Accepted"
                    ? "Підтверджено"
                    : d.status === "Rejected"
                      ? "Відхилено"
                      : "Очікує перевірки"}
                </p>
                <FileDownload id={d.uploadId} />
                <Form
                  busy={r.busy}
                  label="Зафіксувати рішення"
                  onSubmit={(f) =>
                    void r.run(() =>
                      api(`/school/management/documents/${d.id}`, "PUT", {
                        accepted: f.get("decision") === "accept",
                        reason: f.get("reason"),
                      }),
                    )
                  }
                >
                  <label>
                    Рішення
                    <select
                      name="decision"
                      defaultValue={
                        d.status === "Rejected" ? "reject" : "accept"
                      }
                    >
                      <option value="accept">Підтвердити</option>
                      <option value="reject">Відхилити</option>
                    </select>
                  </label>
                  <Field
                    label="Результат перевірки та підстава"
                    name="reason"
                    value={d.decision}
                  />
                </Form>
              </article>
            ))}
          </details>
          <details className="panel">
            <summary>Модерація відгуків</summary>
            {!r.data.reviews.length && <p>Відгуків ще немає.</p>}
            {r.data.reviews.map((review) => (
              <article key={review.id}>
                <h3>
                  {
                    directory.data?.teachers.find(
                      (t) => t.id === review.teacherId,
                    )?.displayName
                  }{" "}
                  · {review.rating}/5
                </h3>
                <p>{review.text}</p>
                <p>{review.hidden ? "Приховано" : "Опубліковано"}</p>
                <Form
                  busy={r.busy}
                  label={
                    review.hidden
                      ? "Повернути до публікації"
                      : "Приховати відгук"
                  }
                  onSubmit={(f) =>
                    void r.run(() =>
                      api(`/school/management/reviews/${review.id}`, "PUT", {
                        hidden: !review.hidden,
                        reason: f.get("reason") || "",
                      }),
                    )
                  }
                >
                  <Field
                    label="Причина модерації"
                    name="reason"
                    required={!review.hidden}
                  />
                </Form>
              </article>
            ))}
          </details>
        </>
      )}
    </section>
  );
}

export function CancellationExceptions() {
  const r = useResource<
    {
      id: string;
      description: string;
      amount: number;
      refunded: boolean;
      createdAt: string;
    }[]
  >("/school/support/cancellations");
  return (
    <details className="panel cancellation-exceptions">
      <summary>Винятки для пізніх скасувань</summary>
      <Messages {...r} />
      {!r.data?.length && <p>Пізніх скасувань немає.</p>}
      {r.data?.map((c) => (
        <article key={c.id}>
          <h3>{c.description}</h3>
          <p>
            {date(c.createdAt)} · {Math.abs(c.amount)} грн ·{" "}
            {c.refunded ? "Повернено" : "Списано"}
          </p>
          {!c.refunded && (
            <Form
              busy={r.busy}
              label="Підтвердити виняток і повернути кошти"
              onSubmit={(f) =>
                void r.run(() =>
                  api(`/school/support/cancellations/${c.id}/waive`, "POST", {
                    text: f.get("reason"),
                  }),
                )
              }
            >
              <Field label="Перевірена причина винятку" name="reason" />
            </Form>
          )}
        </article>
      ))}
    </details>
  );
}
