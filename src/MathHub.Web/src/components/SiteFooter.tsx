export function SiteFooter() {
  return (
    <footer className="site-footer">
      <a className="footer-brand" href="/">
        MathHub<span>.ua</span>
      </a>
      <nav aria-label="Посилання внизу сторінки">
        <a href="/courses">Курси</a>
        <a href="/teachers">Викладачі</a>
        <a href="/practice">Практика</a>
        <a href="/support">Підтримка</a>
      </nav>
      <span>© {new Date().getFullYear()} MathHub.ua</span>
    </footer>
  );
}
