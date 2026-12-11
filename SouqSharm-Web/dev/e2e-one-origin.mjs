// Browser check of sign-in -> dashboard on ONE origin. Runs against dev/mock-api.mjs unless ORIGIN points at a real stack.
// Usage: node dev/e2e-one-origin.mjs <outDir>
import { mkdirSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
const require = createRequire(import.meta.url);
const { chromium } = require('playwright');
const origin = process.env.ORIGIN ?? 'http://localhost:8080';
const out = process.argv[2] ?? 'e2e-out';
mkdirSync(out, { recursive: true });
const results = [];
const check = (name, ok, detail = '') => {
  results.push({ name, ok: Boolean(ok), detail });
  process.stdout.write(`${ok ? 'PASS' : 'FAIL'} ${name} ${detail}\n`);
};

const browser = await chromium.launch();
async function fresh(lang = 'en', width = 1280) {
  const context = await browser.newContext({
    viewport: { width, height: 900 },
    deviceScaleFactor: 1,
    locale: lang,
  });
  await context.addInitScript((l) => {
    try {
      localStorage.setItem('ss_lang', l);
    } catch {
      // Storage blocked: the app then starts in its default language and the language checks fail loudly.
    }
  }, lang);
  return { context, page: await context.newPage() };
}
// Navigation between apps is a full page load, so wait on the address in a way that survives it.
const until = (page, test) => page.waitForFunction(test, undefined, { timeout: 15000 });
const label = {
  en: ['Email or phone', 'Password', 'Sign in'],
  ar: ['البريد الإلكتروني أو الهاتف', 'كلمة المرور', 'تسجيل الدخول'],
};
async function login(page, id, pw = 'pw-test-1', lang = 'en') {
  await page.goto(`${origin}/`);
  await page.getByLabel(label[lang][0]).fill(id);
  await page.getByLabel(label[lang][1], { exact: true }).fill(pw);
  await page.getByRole('button', { name: label[lang][2], exact: true }).click();
}

// 1 sign-in screen, empty submit, wrong password, locked, rate limit
{
  const { context, page } = await fresh('en', 390);
  await page.goto(`${origin}/`);
  await page.getByRole('button', { name: 'Sign in', exact: true }).waitFor();
  await page.screenshot({ path: `${out}/signin-en-390.png` });
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  check(
    'empty submit shows both field errors',
    (await page.getByText('Enter your email or phone number.').count()) === 1 &&
      (await page.getByText('Enter your password.').count()) === 1,
  );
  await page.screenshot({ path: `${out}/signin-empty-en-390.png` });
  for (const [id, text, shot] of [
    ['staff@test', /not right/, 'wrong'],
    ['locked@test', /cannot sign in right now/, 'locked'],
    ['slow@test', /Too many attempts/, 'toomany'],
  ]) {
    await login(page, id, id === 'staff@test' ? 'bad' : 'pw-test-1');
    await page.locator('main [role=alert]').waitFor();
    check(
      `sign-in failure: ${shot}`,
      text.test(await page.locator('main [role=alert]').innerText()),
    );
    check(
      `password cleared after ${shot}`,
      (await page.getByLabel('Password', { exact: true }).inputValue()) === '',
    );
    await page.screenshot({ path: `${out}/signin-${shot}-en-390.png` });
  }
  check(
    'no session cookie after failures',
    (await context.cookies()).every((c) => c.name !== '__Host-ss_at'),
  );
  await context.close();
}
// 2 arabic RTL sign-in
{
  const { context, page } = await fresh('ar', 390);
  await page.goto(`${origin}/`);
  await page.getByRole('button', { name: 'تسجيل الدخول', exact: true }).waitFor();
  check(
    'arabic sign-in is rtl',
    (await page.evaluate(() => document.documentElement.dir)) === 'rtl',
  );
  check(
    'no horizontal overflow (ar 390)',
    await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth),
  );
  await page.screenshot({ path: `${out}/signin-ar-390.png` });
  await context.close();
}
// 3 staff journey on one origin
{
  const { context, page } = await fresh('en', 1280);
  await login(page, 'staff@test');
  await until(page, () => location.pathname === '/admin/stores');
  check('staff lands on /admin/stores', page.url().endsWith('/admin/stores'));
  await page.getByRole('table').waitFor();
  const rows = await page.getByRole('row').count();
  check('stores list shows 20 rows + header', rows === 21, `rows=${rows}`);
  await page.screenshot({ path: `${out}/stores-en-1280.png` });
  const cookies = await context.cookies();
  const at = cookies.find((c) => c.name === '__Host-ss_at');
  const csrf = cookies.find((c) => c.name === '__Host-ss_csrf');
  check(
    'access cookie is HttpOnly + Secure + Strict + Path=/',
    at?.httpOnly && at.secure && at.sameSite === 'Strict' && at.path === '/',
  );
  check('csrf cookie is readable by JS', csrf && !csrf.httpOnly);
  check(
    'page JS cannot read the access token',
    !(await page.evaluate(() => document.cookie)).includes('ss_at'),
  );
  check(
    'no token in storage',
    await page.evaluate(
      () => !JSON.stringify({ ...localStorage, ...sessionStorage }).includes('t0'),
    ),
  );
  // filters + URL + refresh
  await page.getByLabel('Status').selectOption('Active');
  await page.getByLabel('Search by name').fill('Blue');
  await page.getByRole('button', { name: 'Apply filters' }).click();
  await until(page, () => location.search === '?status=Active&search=Blue');
  await page.getByText(/Showing 1 to/).waitFor();
  // The previous rows stay on screen while the new ones load, so wait until the refresh has finished.
  await page.waitForLoadState('networkidle');
  await page.waitForFunction(() => !document.body.innerText.includes('Updating'));
  const summary = await page.getByText(/Showing 1 to/).innerText();
  await page.reload();
  await page.getByText(/Showing 1 to/).waitFor();
  check(
    'deep link survives a refresh with the same filters',
    (await page.getByText(/Showing 1 to/).innerText()) === summary &&
      (await page.getByLabel('Status').inputValue()) === 'Active',
    summary,
  );
  await page.screenshot({ path: `${out}/stores-filtered-en-1280.png` });
  // no results
  await page.getByLabel('Search by name').fill('zzzz');
  await page.getByRole('button', { name: 'Apply filters' }).click();
  await page.getByText('No results').waitFor();
  await page.screenshot({ path: `${out}/stores-noresults-en-1280.png` });
  await page.getByRole('button', { name: 'Clear filters' }).click();
  await page.getByRole('table').waitFor();
  check('clear filters restores a clean address', page.url().endsWith('/admin/stores'));
  // paging
  await page.getByRole('button', { name: 'Next page' }).click();
  await page.getByText('Page 2 of 3').waitFor();
  check('next page updates the address', page.url().endsWith('page=2'));
  await page.goBack();
  await page.getByText('Page 1 of 3').waitFor();
  check('browser back returns to page 1', true);
  // /admin/ opens the list; visiting sign-in while signed in sends to dashboard
  await page.goto(`${origin}/`);
  await until(page, () => location.pathname.startsWith('/admin/'));
  check('sign-in page forwards a signed-in staff member', page.url().includes('/admin/'));
  // logout (needs the CSRF header; the mock answers 403 without it)
  await page.getByRole('button', { name: 'Sign out' }).click();
  await page.getByText('You are signed out').waitFor();
  check(
    'sign-out clears the session',
    !(await context.cookies()).some((c) => c.name === '__Host-ss_at' && c.value),
  );
  await page.screenshot({ path: `${out}/signedout-en-1280.png` });
  await page.getByRole('link', { name: 'Go to sign in' }).click();
  await page.getByRole('button', { name: 'Sign in', exact: true }).waitFor();
  check('signed-out link goes to the sign-in page', new URL(page.url()).pathname === '/');
  await context.close();
}
// 4 arabic stores page
{
  const { context, page } = await fresh('ar', 390);
  await login(page, 'staff@test', 'pw-test-1', 'ar');
  await until(page, () => location.pathname === '/admin/stores');
  await page.getByRole('table').waitFor();
  check(
    'arabic stores page is rtl, no overflow of the page',
    (await page.evaluate(() => document.documentElement.dir)) === 'rtl' &&
      (await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)),
  );
  await page.screenshot({ path: `${out}/stores-ar-390.png` });
  await context.close();
}
// 5 other accounts
{
  const a = await fresh('en', 1280);
  await login(a.page, 'merchant@test');
  await until(a.page, () => location.pathname.startsWith('/vendor/'));
  check('merchant lands on /vendor/', a.page.url().includes('/vendor/'));
  await a.page.goto(`${origin}/admin/stores`);
  await a.page.getByText('This dashboard is not for your account').waitFor();
  check('merchant is kept out of /admin', true);
  await a.page.screenshot({ path: `${out}/merchant-in-admin-en-1280.png` });
  await a.context.close();
  const b = await fresh('en', 1280);
  await login(b.page, 'nostores@test');
  await until(b.page, () => location.pathname.startsWith('/admin/'));
  await b.page.getByText('You do not have access to this').waitFor();
  check(
    'staff without stores.manage sees "denied", not an empty list',
    (await b.page.getByText('stores.manage').count()) > 0 &&
      (await b.page.getByRole('table').count()) === 0,
  );
  await b.page.screenshot({ path: `${out}/denied-en-1280.png` });
  await b.context.close();
  const c = await fresh('en', 390);
  await login(c.page, 'customer@test');
  await c.page.locator('main [role=alert]').waitFor();
  check(
    'customer account is told there is no web dashboard',
    /mobile app/.test(await c.page.locator('main [role=alert]').innerText()) &&
      new URL(c.page.url()).pathname === '/',
  );
  await c.page.screenshot({ path: `${out}/customer-en-390.png` });
  await c.context.close();
}
await browser.close();
writeFileSync(`${out}/checks.json`, JSON.stringify(results, null, 2));
const failed = results.filter((r) => !r.ok);
process.stdout.write(`${results.length - failed.length}/${results.length} passed\n`);
process.exit(failed.length ? 1 : 0);
