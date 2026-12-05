export const contextLabels: Record<string, string> = {
  starter: "Початкова математика",
  elementary: "Дроби та відсотки",
  intermediate: "Алгебра · 7–8 класи",
  advanced: "Алгебра · 9–10 класи",
  proficient: "Підготовка до НМТ",
  master: "Поглиблена математика",
};
const ranks: Record<string, string> = {
  Starter: "Початковий",
  Elementary: "Базовий",
  Intermediate: "Середній",
  Advanced: "Просунутий",
  Proficient: "Високий",
  Master: "Майстерний",
};
const stages: Record<string, string> = {
  "−": "Початковий етап",
  "-": "Початковий етап",
  Core: "Основний етап",
  "+": "Завершальний етап",
};
export const contextLabel = (value: string) =>
  contextLabels[value] ?? "Інший напрям";
export const rankLabel = (value?: string | null) =>
  value ? (ranks[value] ?? "Рівень не визначено") : "Рівень не визначено";
export const subRankLabel = (value?: string | null) =>
  value ? (stages[value] ?? "") : "";
export function levelLabel(rank?: string | null, stage?: string | null) {
  return [rankLabel(rank), subRankLabel(stage)].filter(Boolean).join(" · ");
}

// Existing notifications retain their stored text; present the current terminology.
export function systemText(value: string) {
  if (value.startsWith("Некоректне посилання. Скопіюйте повний рядок"))
    return "Це посилання недійсне. Запросіть новий лист і скористайтеся посиланням із нього.";
  return value
    .replace(/\s*\(локально: \.local\/mail\)\.?\s*$/, ".")
    .replace(/^MathScore/, "Рейтинг знань")
    .replace(/MathScore/g, "рейтинг знань");
}

export function givenName(fullName: string) {
  const parts = fullName.trim().split(/\s+/).filter(Boolean);
  return parts.length >= 2 ? parts[1] : (parts[0] ?? "");
}

export function pointsLabel(value: number) {
  const last = Math.abs(value) % 10,
    lastTwo = Math.abs(value) % 100;
  return lastTwo >= 11 && lastTwo <= 14
    ? "балів"
    : last === 1
      ? "бал"
      : last >= 2 && last <= 4
        ? "бали"
        : "балів";
}
