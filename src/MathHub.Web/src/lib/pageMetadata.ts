import definitions from "./page-meta.json";
export const pageDefinitions: Record<
  string,
  { title: string; description: string; indexable: boolean }
> = definitions;
export function updatePageMetadata(route: string, role?: string) {
  const path = route.split("?")[0];
  let info = pageDefinitions[path] ?? {
    title: "Сторінку не знайдено | MathHub",
    description: "Перевірте адресу або поверніться на головну MathHub.",
    indexable: false,
  };
  if (
    path === "/account" &&
    role &&
    ["Teacher", "Administrator", "Support"].includes(role)
  )
    info =
      pageDefinitions[
        role === "Teacher"
          ? "/teaching"
          : role === "Administrator"
            ? "/management"
            : "/support"
      ];
  if (path === "/access") {
    const purpose = new URLSearchParams(route.split("?")[1]).get("purpose");
    if (purpose === "Verify")
      info = { ...info, title: "Підтвердження email | MathHub" };
    if (purpose === "Invite")
      info = { ...info, title: "Запрошення до MathHub | MathHub" };
  }
  document.title = info.title;
  const meta = (name: string, content: string) => {
    let element = document.querySelector<HTMLMetaElement>(
      `meta[name="${name}"]`,
    );
    if (!element) {
      element = document.createElement("meta");
      element.name = name;
      document.head.append(element);
    }
    element.content = content;
  };
  meta("description", info.description);
  const publicIndexing =
    document.querySelector<HTMLMetaElement>(
      'meta[name="mathhub:public-indexing"]',
    )?.content === "true";
  meta(
    "robots",
    publicIndexing && info.indexable ? "index,follow" : "noindex,nofollow",
  );
  let canonical = document.querySelector<HTMLLinkElement>(
    'link[rel="canonical"]',
  );
  if (!canonical) {
    canonical = document.createElement("link");
    canonical.rel = "canonical";
    document.head.append(canonical);
  }
  const origin =
    document.querySelector<HTMLMetaElement>('meta[name="mathhub:origin"]')
      ?.content || location.origin;
  canonical.href = origin + (pageDefinitions[path] ? path : location.pathname);
}
