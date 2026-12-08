import { useState } from "react";
import { api } from "../../lib/api";
type Reviews = {
  average: number | null;
  count: number;
  entries: {
    id: string;
    rating: number;
    text: string;
    author: string;
    createdAt: string;
  }[];
};
export function PublicTeacherReviews({ teacherId }: { teacherId: string }) {
  const [data, setData] = useState<Reviews | null>(null);
  const [error, setError] = useState("");
  return (
    <details
      className="teacher-reviews"
      onToggle={(e) => {
        if (e.currentTarget.open && !data)
          void api<Reviews>(`/teachers/${teacherId}/reviews`)
            .then(setData)
            .catch((e) => setError(e.message));
      }}
    >
      <summary>Відгуки учнів</summary>
      {error && <p role="alert">{error}</p>}
      {data?.entries.length === 0 && <p>Відгуків поки немає.</p>}
      {data?.entries.map((r) => (
        <article key={r.id}>
          <strong>
            {r.author} · {r.rating}/5
          </strong>
          <p>{r.text}</p>
        </article>
      ))}
    </details>
  );
}
