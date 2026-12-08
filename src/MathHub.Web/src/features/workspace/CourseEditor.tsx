import { useEffect, useState } from "react";
import { api } from "../../lib/api";
import { contextLabels } from "../../lib/labels";
import { Field, Form } from "./Workspace";
export type EditableCourse = {
  id: string;
  title: string;
  description: string;
  context: string;
  pricePerLesson: number;
  slotsJson: string;
  active: boolean;
  teacherId: string | null;
  format: string;
  studyMode: string;
  weeklyLessons: number;
  purpose: string;
  minAge: number;
  maxAge: number;
  comparisonPrice: number | null;
  location: string;
};
export function CourseEditor({
  course,
  busy,
  save,
  own = false,
}: {
  course?: Partial<EditableCourse>;
  busy: boolean;
  save: (body: unknown) => void;
  own?: boolean;
}) {
  const [format, setFormat] = useState(course?.format ?? "Group");
  const [mode, setMode] = useState(course?.studyMode ?? "Online");
  const [teachers, setTeachers] = useState<
    { id: string; displayName: string }[]
  >([]);
  useEffect(() => {
    if (!own)
      void api<{
        teachers: {
          id: string;
          displayName: string;
          active: boolean;
          verified: boolean;
        }[];
      }>("/management/overview")
        .then((r) =>
          setTeachers(r.teachers.filter((t) => t.active && t.verified)),
        )
        .catch(() => {});
  }, [own]);
  return (
    <Form
      busy={busy}
      onSubmit={(f) =>
        save({
          title: f.get("title"),
          description: f.get("description"),
          context: f.get("context"),
          pricePerLesson: Number(f.get("price")),
          slots: String(f.get("slots"))
            .split("\n")
            .map((s) => s.trim())
            .filter(Boolean),
          active: f.get("active") === "on",
          teacherId: own ? course?.teacherId : f.get("teacher") || null,
          format,
          studyMode: mode,
          weeklyLessons: Number(f.get("weekly")),
          purpose: f.get("purpose"),
          minAge: Number(f.get("minAge")),
          maxAge: Number(f.get("maxAge")),
          comparisonPrice:
            format === "Group" && f.get("comparison")
              ? Number(f.get("comparison"))
              : null,
          location: mode === "Offline" ? f.get("location") : "",
        })
      }
    >
      <Field label="Назва курсу" name="title" value={course?.title} />
      <label>
        Опис
        <textarea
          required
          name="description"
          maxLength={3000}
          defaultValue={course?.description}
        />
      </label>
      <label>
        Навчальний напрям
        <select name="context" defaultValue={course?.context ?? "intermediate"}>
          {Object.entries(contextLabels).map(([id, name]) => (
            <option value={id} key={id}>
              {name}
            </option>
          ))}
        </select>
      </label>
      {!own && (
        <label>
          Викладач
          <select name="teacher" defaultValue={course?.teacherId ?? ""}>
            <option value="">Призначити пізніше</option>
            {teachers.map((t) => (
              <option value={t.id} key={t.id}>
                {t.displayName}
              </option>
            ))}
          </select>
        </label>
      )}
      <div className="school-form-grid">
        <label>
          Формат
          <select value={format} onChange={(e) => setFormat(e.target.value)}>
            <option value="Group">Мінігрупа</option>
            <option value="Individual">Індивідуально</option>
          </select>
        </label>
        <label>
          Навчання
          <select value={mode} onChange={(e) => setMode(e.target.value)}>
            <option value="Online">Онлайн</option>
            <option value="Offline">Очно</option>
          </select>
        </label>
        <Field
          label="Занять на тиждень (1–7)"
          name="weekly"
          type="number"
          value={course?.weeklyLessons ?? 2}
        />
        <label>
          Мета
          <select name="purpose" defaultValue={course?.purpose ?? "Foundation"}>
            <option value="Foundation">Базові навички</option>
            <option value="Nmt">НМТ</option>
            <option value="Olympiad">Олімпіади</option>
            <option value="University">Університетська математика</option>
          </select>
        </label>
        <Field
          label="Вік від (5–100)"
          name="minAge"
          type="number"
          value={course?.minAge ?? 5}
        />
        <Field
          label="Вік до (5–100)"
          name="maxAge"
          type="number"
          value={course?.maxAge ?? 100}
        />
      </div>
      <label>
        Вартість заняття, грн
        <input
          type="number"
          required
          name="price"
          min="1"
          max="100000"
          step="0.01"
          defaultValue={course?.pricePerLesson ?? 300}
        />
      </label>
      {format === "Group" && (
        <label>
          Індивідуальний тариф для порівняння, грн
          <input
            type="number"
            name="comparison"
            min="1"
            max="100000"
            step="0.01"
            defaultValue={course?.comparisonPrice ?? undefined}
          />
        </label>
      )}
      {mode === "Offline" && (
        <Field
          label="Місце очних занять"
          name="location"
          value={course?.location}
        />
      )}
      <label>
        Розклад (кожен слот із нового рядка)
        <textarea
          required
          name="slots"
          defaultValue={
            course?.slotsJson
              ? JSON.parse(course.slotsJson).join("\n")
              : "Вівторок і четвер · 18:00"
          }
        />
      </label>
      <label className="check-label">
        <input
          type="checkbox"
          name="active"
          defaultChecked={course?.active ?? true}
        />
        Курс доступний у каталозі
      </label>
    </Form>
  );
}
