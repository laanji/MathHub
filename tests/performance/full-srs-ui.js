import { browser } from 'k6/browser';
import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';
const completed = new Counter('viewports_completed');
const f = JSON.parse(open(__ENV.FIXTURES));
if (f.baseUrl !== 'https://localhost:5091') throw Error('Isolated Lab6 only');
export const options = { scenarios: { ui: { executor: 'shared-iterations', vus: 1, iterations: 1, maxDuration: '6m', options: { browser: { type: 'chromium' } } } }, thresholds: { checks: ['rate==1'], viewports_completed: ['count==3'] } };
function assert(name, value) { if (!check(value, { [name]: x => !!x })) throw Error(name); }
async function session(user, viewport) {
  const response = http.post(f.baseUrl + '/api/auth/login', JSON.stringify({ email: user.email, password: user.password }), { headers: { 'Content-Type': 'application/json', Origin: f.baseUrl } });
  if (response.status !== 200) throw Error('Synthetic login failed: ' + response.status);
  const context = await browser.newContext({ viewport });
  await context.addCookies([{ name: 'mathhub.refresh', value: response.cookies['mathhub.refresh'][0].value, domain: 'localhost', path: '/api/auth', secure: true, httpOnly: true, sameSite: 'Strict' }]);
  return context;
}
async function layout(page, label) { assert(label + ' fits viewport', await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1)); }
async function shot(page, name) { await page.screenshot({ path: __ENV.SCREENS + '/' + name + '.png', fullPage: false }); }
async function scroll(page, selector) { await page.evaluate(s => {const e=document.querySelector(s);if(e)window.scrollTo({top:Math.max(0,e.getBoundingClientRect().top+scrollY-150),behavior:'instant'});}, selector); }
export default async function () {
  completed.add(0);
  const sizes = [{ width: 1920, height: 1080 }, { width: 1366, height: 768 }, { width: 390, height: 844 }];
  for (let i = 0; i < sizes.length; i++) {
    const viewportStarted = Date.now();
    const viewport = sizes[i], suffix = String(viewport.width);
    const guest = await browser.newContext({ viewport });
    try {
      const page = await guest.newPage();
      await page.goto(f.baseUrl + '/', { waitUntil: 'load' });
      await page.locator('.course-offer').first().waitFor({ state: 'visible' });
      assert('No decorative lead-ins ' + suffix, await page.locator('.hero-badge, .home-kicker, .eyebrow').count() === 0);
      assert('Reference and current tariffs ' + suffix, await page.locator('.monthly-price-comparison s').count() >= 3);
      assert('Faint math pattern configured ' + suffix, await page.evaluate(() => getComputedStyle(document.body, '::before').backgroundImage.includes('math-pattern.svg')));
      await layout(page, 'Home ' + suffix);await shot(page, 'home-' + suffix);
      await scroll(page, '#contact');
      assert('Three contact methods ' + suffix, await page.locator('.contact-links a').count() === 3);
      assert('Demonstration email ' + suffix, await page.locator('.contact-links a[href^="mailto:"]').getAttribute('href') === 'mailto:hello@mathhub.example');
      await layout(page, 'Contacts ' + suffix);await shot(page, 'contacts-' + suffix);
      await page.goto(f.baseUrl + '/courses', { waitUntil: 'load' });
      await page.locator('.course-offer').first().waitFor({ state: 'visible' });
      await page.getByLabel('Формат занять', { exact: true }).selectOption('Individual');
      await page.getByLabel('Спосіб навчання', { exact: true }).selectOption('Offline');
      await page.waitForFunction(() => document.querySelector('.course-offer')?.textContent?.includes('Індивідуально'));
      assert('Individual offline filter ' + suffix, await page.locator('.course-offer').count() >= 1);
      await layout(page, 'Catalog ' + suffix);await shot(page, 'catalog-' + suffix);
    } finally { await guest.close(); }

    const student = await session(f.student, viewport);
    try {
      const page = await student.newPage();await page.goto(f.baseUrl + '/progress', { waitUntil: 'load' });
      await page.getByRole('button', { name: 'Завантажити PDF', exact: true }).waitFor({ state: 'visible' });
      assert('Certificate and module shown ' + suffix, await page.locator('.certificate-card').count() >= 1);
      await scroll(page, '.school-progress');await layout(page, 'Progress ' + suffix);await shot(page, 'progress-' + suffix);
      await page.getByRole('button', { name: 'Ліги та серія', exact: true }).click();
      await page.locator('.subrank-card progress').waitFor({ state: 'visible' });
      assert('Subrank range is bounded ' + suffix, await page.locator('.subrank-card progress').getAttribute('max') === '100');
      await page.getByText('Моя участь у лізі', { exact: true }).click();
      await page.locator('.school-progress input[name="alias"]').fill('UI-лідер-' + suffix);
      await page.locator('.school-progress button[type="submit"]').click();
      await page.locator('.school-progress .notice').waitFor({ state: 'visible' });
      assert('League settings saved through UI ' + suffix, true);
      await layout(page, 'League ' + suffix);await shot(page, 'league-' + suffix);
      await page.goto(f.baseUrl + '/certificate?code=' + f.certificate.code, { waitUntil: 'load' });
      await page.getByRole('button', { name: 'Перевірити', exact: true }).click();
      await page.getByText('Сертифікат дійсний', { exact: true }).waitFor({ state: 'visible' });
      assert('Certificate verification through UI ' + suffix, true);await layout(page, 'Certificate ' + suffix);await shot(page, 'verify-' + suffix);
    } finally { await student.close(); }

    const admin = await session(f.admin, viewport);
    try {
      const page = await admin.newPage();await page.goto(f.baseUrl + '/management', { waitUntil: 'load' });
      await page.getByRole('button', { name: 'Правила й перевірки', exact: true }).click();
      await page.getByText('Повторна діагностика й тривалість резерву', { exact: true }).click();
      await page.locator('.school-management input[name="retake"]').waitFor({ state: 'visible' });
      await scroll(page, '.school-management');await layout(page, 'Management ' + suffix);await shot(page, 'management-' + suffix);
      assert('Moderation and document controls available ' + suffix, await page.getByText('Модерація відгуків', { exact: true }).count() === 1);
    } finally { await admin.close(); }

    const teacher = await session(f.teacher, viewport);
    try {
      const page = await teacher.newPage();await page.goto(f.baseUrl + '/teaching', { waitUntil: 'load' });
      await page.getByText('Мій профіль і доступний час', { exact: true }).click();
      await page.locator('.school-teaching input[name="experience"]').waitFor({ state: 'visible' });
      assert('Teacher module control available ' + suffix, await page.getByText('Відкрити навчальний модуль', { exact: true }).count() === 1);
      await scroll(page, '.school-teaching');await layout(page, 'Teacher ' + suffix);await shot(page, 'teacher-' + suffix);
    } finally { await teacher.close(); }

    const parent = await session(f.parent, viewport);
    try {
      const page = await parent.newPage();await page.goto(f.baseUrl + '/progress', { waitUntil: 'load' });
      await page.getByRole('button', { name: 'Ліги та серія', exact: true }).click();
      await page.locator('.school-progress input[name="alias"]').waitFor({ state: 'visible' });
      assert('Parent consent control ' + suffix, await page.locator('.school-progress input[name="optIn"]').count() === 1);
      await layout(page, 'Parent ' + suffix);
    } finally { await parent.close(); }

    const child = await session(f.child, viewport);
    try {
      const page = await child.newPage();await page.goto(f.baseUrl + '/progress', { waitUntil: 'load' });
      await page.getByRole('button', { name: 'Ліги та серія', exact: true }).click();
      await page.getByText('Попросіть батьків налаштувати вашу участь у своєму акаунті.', { exact: true }).waitFor({ state: 'visible' });
      assert('Child cannot enable own league ' + suffix, await page.locator('.school-progress input[name="optIn"]').count() === 0);await layout(page, 'Child ' + suffix);
    } finally { await child.close(); }
    completed.add(1);
    // Each real page load uses the real refresh endpoint. Respect the existing
    // 20/minute IP auth limit rather than weakening security for the test.
    if (i < sizes.length - 1) {
      let remaining = Math.max(0, 62 - (Date.now() - viewportStarted) / 1000);
      while (remaining > 0) { const pause = Math.min(25, remaining); sleep(pause); remaining -= pause; }
    }
  }
}
export function handleSummary(data) { return { [__ENV.RESULT]: JSON.stringify(data, null, 2) }; }
