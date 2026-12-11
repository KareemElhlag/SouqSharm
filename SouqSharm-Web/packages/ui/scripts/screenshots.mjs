// Photographs every UI state of the preview gallery and checks layout basics.
// Usage: node scripts/screenshots.mjs <output-dir> [base-url]
// Needs Playwright with Chromium (preinstalled in the cloud workspace) and `pnpm preview` running.
import { createRequire } from 'node:module';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const require = createRequire(import.meta.url);
const { chromium } = require('playwright');

const out = process.argv[2];
const base = process.argv[3] ?? 'http://localhost:5199';
if (!out)
  throw new Error('Pass the output directory: node scripts/screenshots.mjs <dir> [base-url]');
mkdirSync(out, { recursive: true });

const widths = [360, 768, 1280];
const languages = ['ar', 'en'];
const states = [
  'loading',
  'ready',
  'empty',
  'no-results',
  'denied',
  'offline',
  'offline-stale',
  'error',
  'error-stale',
  'refreshing',
];

const browser = await chromium.launch();
const report = [];

async function shoot(page, width, lang, state, extra = '') {
  await page.setViewportSize({ width, height: 800 });
  await page.goto(`${base}/?state=${state}&lang=${lang}`, { waitUntil: 'networkidle' });
  await page.waitForSelector('main');
  const checks = await page.evaluate(() => ({
    dir: document.documentElement.dir,
    lang: document.documentElement.lang,
    overflowX: document.documentElement.scrollWidth > document.documentElement.clientWidth,
    mainCount: document.querySelectorAll('main').length,
    h1Count: document.querySelectorAll('h1').length,
  }));
  const file = `${width}-${lang}-${state}${extra}.png`;
  await page.screenshot({ path: join(out, file), fullPage: true });
  report.push({ file, ...checks });
  return file;
}

const context = await browser.newContext({ deviceScaleFactor: 1 });
const page = await context.newPage();
for (const width of widths)
  for (const lang of languages) for (const state of states) await shoot(page, width, lang, state);
// Russian runs longer than English: check the shell and two states at the widest and narrowest widths.
for (const width of [360, 1280])
  for (const state of ['ready', 'denied']) await shoot(page, width, 'ru', state);

// Keyboard: the first Tab stop is the skip link, and it moves focus to <main>.
await page.setViewportSize({ width: 1280, height: 800 });
await page.goto(`${base}/?state=ready&lang=en`, { waitUntil: 'networkidle' });
await page.keyboard.press('Tab');
const firstStop = await page.evaluate(() => document.activeElement?.textContent?.trim() ?? '');
await page.keyboard.press('Enter');
const afterSkip = await page.evaluate(() => document.activeElement?.tagName ?? '');
report.push({ keyboard: { firstStop, afterSkipFocusedTag: afterSkip } });

// Drawer: below 768px the menu is a labelled button that opens the navigation and closes with Escape.
await page.setViewportSize({ width: 360, height: 800 });
await page.goto(`${base}/?state=ready&lang=ar`, { waitUntil: 'networkidle' });
await page.getByRole('button', { name: 'القائمة' }).click();
await page.waitForSelector('[role="dialog"]');
await page.screenshot({ path: join(out, '360-ar-drawer-open.png'), fullPage: false });
await page.keyboard.press('Escape');
const drawerClosed = (await page.locator('[role="dialog"]').count()) === 0;
const focusReturned = await page.evaluate(() => document.activeElement?.textContent?.trim() ?? '');
report.push({ drawer: { closedByEscape: drawerClosed, focusReturnedTo: focusReturned } });

await browser.close();
writeFileSync(join(out, 'checks.json'), JSON.stringify(report, null, 2));
const problems = report.filter(
  (r) => r.overflowX === true || ((r.mainCount === 1) === false && 'mainCount' in r),
);
process.stdout.write(`${report.length} entries, ${problems.length} layout problems\n`);
if (problems.length > 0) {
  process.stdout.write(JSON.stringify(problems, null, 2) + '\n');
  process.exitCode = 1;
}
