import { test, expect, Page, APIRequestContext } from '@playwright/test';
import { registerViaApi } from '../fixtures/auth';
import { createDevice, createHouse } from '../fixtures/maintenance-seed';

/**
 * Content-Security-Policy guard (#537, fix F1 of the security audit).
 *
 * The frontend sends its target CSP in `Content-Security-Policy-Report-Only` (HouseFlow.WebHost applies the
 * `globalHeaders` of staticwebapp.config.json, like the Azure Static Web App). Report-Only blocks nothing but still
 * fires `securitypolicyviolation`: this suite fails on any such event during login → house → device, so a change that
 * the policy would block once enforced (a new inline script, a new origin…) is caught here, before enforcement.
 *
 * With PostHog consent the whole chain is exercised against local stubs (PostHog is never contacted): the script from
 * eu-assets.i.posthog.com (script-src), its `blob:` worker (worker-src) and its connection to eu.i.posthog.com
 * (connect-src). The CSP is evaluated before Playwright intercepts a request, so the stubs do not hide a violation.
 */

const FRONTEND_URL = process.env.FRONTEND_URL || 'http://localhost:3000';
const PASSWORD = 'TestPassword123!';
const FAKE_KEY = 'phc_e2eFakeKey123';
const REPORT_ONLY = 'content-security-policy-report-only';

/** Collects every `securitypolicyviolation` of every document of the page, whatever the navigation. */
async function watchViolations(page: Page): Promise<string[]> {
  const violations: string[] = [];
  await page.exposeFunction('__reportCspViolation', (v: string) => violations.push(v));
  await page.addInitScript(() => {
    window.addEventListener('securitypolicyviolation', (e) => {
      (window as any).__reportCspViolation(
        `${e.effectiveDirective} blocked ${e.blockedURI || '(inline)'} at ${e.documentURI} [${e.disposition}] ${e.sample}`);
    }, true);
  });
  // Belt and braces: Chrome also logs the violation in the console.
  page.on('console', (m) => {
    if (/Content Security Policy|Content-Security-Policy/i.test(m.text())) violations.push(`console: ${m.text()}`);
  });
  return violations;
}

/** A user with one house and one device. */
async function seed(request: APIRequestContext) {
  const user = await registerViaApi(request, { firstName: 'Csp', lastName: 'Tester' });
  const s = { token: user.token, refreshCookie: user.refreshCookie, userId: user.userId };
  const houseId = await createHouse(request, s, 'Maison CSP');
  await createDevice(request, s, houseId, { name: 'Chaudière CSP', type: 'Chaudière Gaz' });
  return { email: user.email };
}

async function openLoginPage(page: Page) {
  const login = await page.goto(`${FRONTEND_URL}/fr/login`);
  // The guard would pass for nothing if the policy were not sent on the document.
  const policy = login!.headers()[REPORT_ONLY];
  expect(policy, `${REPORT_ONLY} header on the login document`).toBeTruthy();
  expect(policy).toContain("script-src 'self' 'wasm-unsafe-eval'");
  expect(login!.headers()['content-security-policy']).toContain("frame-ancestors 'none'");
  expect(login!.headers()['x-content-type-options']).toBe('nosniff');
}

/** The UI path login → house → device, from the login page. */
async function signIn(page: Page, email: string) {
  // Typed key by key, like session-persistence.spec.ts: the Blazor bindings follow the input events.
  const emailField = page.getByPlaceholder('you@example.com');
  await emailField.click();
  await emailField.pressSequentially(email, { delay: 30 });
  await expect(emailField).toHaveValue(email);
  const passwordField = page.getByPlaceholder('••••••••');
  await passwordField.click();
  await passwordField.pressSequentially(PASSWORD, { delay: 30 });
  await expect(passwordField).toHaveValue(PASSWORD);
  await page.getByRole('button', { name: /se connecter|sign in/i }).click();
  // One house: the app lands on it, otherwise on the dashboard (then the house card).
  await expect(page).toHaveURL(/\/fr\/(dashboard|houses\/[a-f0-9-]+)$/, { timeout: 15000 });
  if (/dashboard$/.test(page.url())) await page.getByTestId('dashboard-houses').getByRole('link').first().click();
  await expect(page).toHaveURL(/\/fr\/houses\/[a-f0-9-]+$/);
  await page.getByTestId('device-row-link').first().click();
  await expect(page).toHaveURL(/\/fr\/devices\/[a-f0-9-]+$/);
  await expect(page.getByRole('heading', { level: 1, name: 'Chaudière CSP' })).toBeVisible();
  await page.waitForLoadState('networkidle');
}

test.describe('CSP Report-Only (#537)', () => {
  test('connexion → maison → appareil sans consentement : aucune violation', async ({ page, request }) => {
    const violations = await watchViolations(page);
    const { email } = await seed(request);

    await openLoginPage(page);
    await signIn(page, email);

    expect(violations).toEqual([]);
  });

  test('connexion → maison → appareil avec consentement PostHog : script, worker blob: et connexion sans violation', async ({ page, request }) => {
    const violations = await watchViolations(page);
    const { email } = await seed(request);

    // Runtime config with a PostHog key, as in production.
    await page.route('**/appsettings.json', async (route) => {
      const response = await route.fetch();
      const config = await response.json();
      await route.fulfill({ response, json: { ...config, PostHogKey: FAKE_KEY } });
    });
    // Stand-in for array.js: what PostHog does that the policy must allow — a worker from a blob: URL (session
    // replay) and a request to the ingestion host. Flags let the test check that each one really ran.
    const cors = { 'access-control-allow-origin': '*' };
    await page.route('https://eu-assets.i.posthog.com/**', (route) => route.fulfill({
      contentType: 'application/javascript',
      headers: cors,
      body: `
        const worker = new Worker(URL.createObjectURL(new Blob(['onmessage = () => postMessage("pong")'], { type: 'text/javascript' })));
        worker.onmessage = () => { window.__phWorker = true; };
        worker.postMessage('ping');
        fetch('https://eu.i.posthog.com/e/', { method: 'POST', body: '{}' })
          .then(() => { window.__phFetch = true; }, () => { window.__phFetch = false; });
        window.__phLoaded = true;`,
    }));
    await page.route('https://eu.i.posthog.com/**', (route) => route.fulfill({ status: 200, contentType: 'application/json', headers: cors, body: '{}' }));

    await openLoginPage(page);
    await page.getByTestId('cookie-accept').click();
    await expect.poll(() => page.evaluate(() => (window as any).__phLoaded === true)).toBe(true);
    await expect.poll(() => page.evaluate(() => (window as any).__phWorker === true)).toBe(true);
    await expect.poll(() => page.evaluate(() => (window as any).__phFetch === true)).toBe(true);

    await signIn(page, email);

    expect(violations).toEqual([]);
  });
});
