import pages from "./page-meta.json";
export const currentRoute = () => location.pathname + location.search;
export function safeReturnPath(value: string | null) {
  const candidate = value?.startsWith("#/") ? value.slice(1) : value;
  if (!candidate || !candidate.startsWith("/") || candidate.startsWith("//"))
    return "/account";
  const url = new URL(candidate, location.origin);
  return url.origin === location.origin &&
    Object.hasOwn(pages, url.pathname) &&
    !["/login", "/register", "/access"].includes(url.pathname)
    ? url.pathname + url.search
    : "/account";
}
export function navigate(path: string, replace = false) {
  const url = new URL(path, location.origin);
  if (url.origin !== location.origin) return;
  history[replace ? "replaceState" : "pushState"](
    {},
    "",
    url.pathname + url.search + url.hash,
  );
  dispatchEvent(new PopStateEvent("popstate"));
}
export function installNavigation(changed: () => void) {
  const legacy = () => {
    if (location.hash.startsWith("#/")) {
      const path = location.hash
        .slice(1)
        .replace(/(?:\\|%5c)u0026/gi, "&")
        .replace(/&amp;/g, "&");
      const url = new URL(path, location.origin);
      if (url.origin === location.origin)
        history.replaceState({}, "", url.pathname + url.search);
    }
    changed();
  };
  const click = (event: MouseEvent) => {
    if (
      event.defaultPrevented ||
      event.button !== 0 ||
      event.ctrlKey ||
      event.metaKey ||
      event.shiftKey ||
      event.altKey
    )
      return;
    const link = (event.target as Element).closest<HTMLAnchorElement>(
      "a[href]",
    );
    if (!link || link.target || link.hasAttribute("download")) return;
    const url = new URL(link.href, location.origin);
    if (
      url.origin !== location.origin ||
      !Object.hasOwn(pages, url.pathname) ||
      (url.hash && !url.hash.startsWith("#/"))
    )
      return;
    event.preventDefault();
    navigate(url.pathname + url.search + url.hash);
  };
  document.addEventListener("click", click);
  window.addEventListener("popstate", changed);
  window.addEventListener("hashchange", legacy);
  legacy();
  return () => {
    document.removeEventListener("click", click);
    window.removeEventListener("popstate", changed);
    window.removeEventListener("hashchange", legacy);
  };
}
