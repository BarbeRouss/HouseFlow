import { test, expect, Page, Route } from '@playwright/test';
import {
  createDevice, createHouse, createType, monthsAgo, openAs, registerUser, Session,
} from '../fixtures/maintenance-seed';

/**
 * #517 · C6 — every value that comes from the API is a skeleton until the answer arrives: never a default
 * state (« Aucun entretien », « Sans période », « À renseigner », a status badge) before the response.
 *
 * The API answer is held by a route (released by the test, no fixed timer) so the loading state can be
 * inspected for as long as needed; the request then goes on to the real API.
 */

const FRONTEND_URL = process.env.FRONTEND_URL || 'http://localhost:3000';

const DASHBOARD = /\/api\/v1\/dashboard(\?.*)?$/;
const houseUrl = (id: string) => new RegExp(`/api/v1/houses/${id}(\\?.*)?$`);
const deviceUrl = (id: string) => new RegExp(`/api/v1/devices/${id}(\\?.*)?$`);

/** Holds the matching API requests while blocked; `release()` lets them (and the next ones) through to the real API. */
function holdRequests(page: Page, pattern: RegExp) {
  let gate: Promise<void> = Promise.resolve();
  let open: () => void = () => {};
  let waiting = 0;
  return {
    async install() {
      await page.route(pattern, async (route: Route) => {
        waiting++;
        await gate;
        waiting--;
        await route.continue();
      });
    },
    block() { gate = new Promise<void>(resolve => { open = resolve; }); },
    release() { open(); },
    /** Number of requests currently held. */
    get waiting() { return waiting; },
  };
}

/** What a screen must never show before the answer: a default state label, a status badge, a house / device / maintenance row. */
async function expectNoDefaultState(page: Page) {
  for (const text of ['Aucun entretien', 'Sans période', 'À renseigner']) {
    await expect(page.getByText(text), `« ${text} » before the answer`).toHaveCount(0);
  }
  // (the app icon of the header carries a data-status too: it is not a status of a maintenance / device / house)
  await expect(page.locator(
    '[data-testid="maintenance-row"], [data-testid="device-row"], [data-testid="house-card"], [data-status]:not([data-testid="app-icon"])',
  )).toHaveCount(0);
}

/** A house with one device per state: late, « À renseigner » (period, no intervention yet) and « Aucun entretien » (no type at all). */
async function seedHouse(request: Parameters<typeof registerUser>[0]) {
  const s = await registerUser(request, 'Skel', 'Eton');
  const houseId = await createHouse(request, s, 'Maison squelette');
  const lateId = await createDevice(request, s, houseId, { name: 'Chaudière', type: 'Chaudière Gaz' });
  await createType(request, s, lateId, { name: 'Entretien annuel', intervalMonths: 12, lastInterventionDate: monthsAgo(14) });
  await createType(request, s, lateId, { name: 'Ramonage', intervalMonths: 12 }); // « À renseigner »
  await createType(request, s, lateId, { name: 'Contrôle libre', intervalMonths: null }); // « Sans période »
  const toFillId = await createDevice(request, s, houseId, { name: 'Pompe', type: 'Autre' });
  await createType(request, s, toFillId, { name: 'Purge', intervalMonths: 12 });
  const emptyId = await createDevice(request, s, houseId, { name: 'Alarme', type: 'Alarme' });
  return { s, houseId, lateId, toFillId, emptyId };
}

async function expectLoading(page: Page, scope = page.locator('body')) {
  await expect(scope.getByTestId('async-loading')).toBeVisible();
  await expect(scope.getByTestId('async-section').first()).toHaveAttribute('aria-busy', 'true');
  await expect(scope.getByTestId('async-loading').locator('.hf-skeleton').first()).toBeVisible();
}

async function expectLoaded(page: Page, scope = page.locator('body')) {
  await expect(scope.getByTestId('async-loading')).toHaveCount(0);
  await expect(scope.getByTestId('async-section').first()).toHaveAttribute('aria-busy', 'false');
}

for (const viewport of [{ width: 375, height: 812 }, { width: 1280, height: 720 }]) {
  test.describe(`Skeletons before the API answer — ${viewport.width} px`, () => {
    test.use({ viewport });

    test('P07 Accueil: skeletons, no default state; then the states received', async ({ page, request }) => {
      const { s } = await seedHouse(request);
      const hold = holdRequests(page, DASHBOARD);
      await hold.install();
      hold.block();
      await openAs(page, s, '/fr/dashboard');

      await expectLoading(page);
      await expect(page.getByTestId('dashboard-greeting')).toHaveCount(0);
      await expectNoDefaultState(page);

      hold.release();
      await expect(page.getByTestId('dashboard-greeting')).toBeVisible();
      await expect(page.getByTestId('group-overdue')).toContainText('Entretien annuel');
      await expect(page.getByTestId('dashboard-to-fill')).toContainText('À renseigner');
      await expectLoaded(page);
      // The arrival is announced once, by a short polite sentence (not by the whole list).
      await expect(page.getByTestId('async-status').first()).toHaveText('Contenu chargé');
    });

    test('P09 Maison: skeletons, no default state; then status, fraction and « À renseigner » / « Aucun entretien »', async ({ page, request }) => {
      const { s, houseId } = await seedHouse(request);
      const hold = holdRequests(page, houseUrl(houseId));
      await hold.install();
      hold.block();
      await openAs(page, s, `/fr/houses/${houseId}`);

      const scope = page.getByTestId('house-page');
      await expectLoading(page, scope);
      await expect(page.getByTestId('house-name')).toHaveCount(0);
      await expectNoDefaultState(page);

      hold.release();
      await expect(page.getByTestId('house-name')).toHaveText('Maison squelette');
      const rows = page.getByTestId('device-row');
      await expect(rows).toHaveCount(3);
      await expect(rows.filter({ hasText: 'Chaudière' })).toContainText('En retard');
      await expect(rows.filter({ hasText: 'Pompe' })).toContainText('À renseigner');
      await expect(rows.filter({ hasText: 'Alarme' })).toContainText('Aucun entretien');
      await expectLoaded(page, scope);
    });

    test('P10 Appareil: skeletons, no default state; then « En retard », « À renseigner » and « Sans période »', async ({ page, request }) => {
      const { s, lateId } = await seedHouse(request);
      const hold = holdRequests(page, deviceUrl(lateId));
      await hold.install();
      hold.block();
      await openAs(page, s, `/fr/devices/${lateId}`);

      const scope = page.getByTestId('device-page');
      await expectLoading(page, scope);
      await expect(page.getByTestId('device-name')).toHaveCount(0);
      await expectNoDefaultState(page);

      hold.release();
      await expect(page.getByTestId('device-name')).toHaveText('Chaudière');
      const rows = page.getByTestId('maintenance-row');
      await expect(rows).toHaveCount(3);
      await expect(rows.filter({ hasText: 'Entretien annuel' })).toContainText('En retard');
      await expect(rows.filter({ hasText: 'Ramonage' })).toContainText('À renseigner');
      await expect(rows.filter({ hasText: 'Contrôle libre' })).toContainText('Sans période');
      await expectLoaded(page, scope);
    });
  });
}

test.describe('Skeletons: layout, error, reload', () => {
  test('A skeleton row has the height of the real row (no jump on arrival, 1280 px)', async ({ page, request }) => {
    const { s } = await seedHouse(request);
    const hold = holdRequests(page, DASHBOARD);
    await hold.install();
    hold.block();
    await page.setViewportSize({ width: 1280, height: 720 });
    await openAs(page, s, '/fr/dashboard');

    await expectLoading(page);
    const skeletonRow = page.getByTestId('async-loading').locator('.hf-row').first();
    const before = (await skeletonRow.boundingBox())!.height;

    hold.release();
    const realRow = page.getByTestId('group-overdue').getByTestId('maintenance-row').first();
    await expect(realRow).toBeVisible();
    const after = (await realRow.boundingBox())!.height;
    expect(Math.abs(after - before), `skeleton row ${before}px vs real row ${after}px`).toBeLessThanOrEqual(4);
  });

  test('The number of skeleton rows is the number of rows of the last load of the same list in the session (3 the first time)', async ({ page, request }) => {
    const s: Session = await registerUser(request, 'Skel', 'Count');
    const houseId = await createHouse(request, s, 'Maison une ligne');
    const deviceId = await createDevice(request, s, houseId, { name: 'Chaudière', type: 'Chaudière Gaz' });
    await createType(request, s, deviceId, { name: 'Entretien annuel', intervalMonths: 12, lastInterventionDate: monthsAgo(3) });

    const hold = holdRequests(page, houseUrl(houseId));
    await hold.install();
    hold.block();
    await openAs(page, s, `/fr/houses/${houseId}`);

    // First visit: nothing known yet → 3 rows, although the house has a single device.
    await expectLoading(page);
    await expect(page.getByTestId('async-loading').locator('.hf-row')).toHaveCount(3);
    hold.release();
    await expect(page.getByTestId('device-row')).toHaveCount(1);

    // Back on the page (client-side navigation, same session): as many rows as the first time.
    await page.getByTestId('device-row-link').click();
    await expect(page).toHaveURL(/\/fr\/devices\//);
    await expect(page.getByTestId('device-name')).toBeVisible();
    hold.block();
    await page.goBack();
    await expectLoading(page);
    await expect(page.getByTestId('async-loading').locator('.hf-row')).toHaveCount(1);
    hold.release();
    await expect(page.getByTestId('device-row')).toHaveCount(1);
  });

  test('A 500 answer replaces the skeleton with the error message and « Réessayer » (never an endless skeleton); retry loads', async ({ page, request }) => {
    const { s } = await seedHouse(request);
    let fail = true;
    await page.route(DASHBOARD, async (route: Route) => {
      if (!fail) return route.continue();
      await route.fulfill({
        status: 500, contentType: 'application/problem+json',
        headers: { 'Access-Control-Allow-Origin': new URL(page.url() || FRONTEND_URL).origin, 'Access-Control-Allow-Credentials': 'true' },
        body: JSON.stringify({ status: 500, title: 'boom' }),
      });
    });
    await openAs(page, s, '/fr/dashboard');

    const error = page.getByTestId('async-error');
    await expect(error).toBeVisible();
    await expect(error.getByRole('button', { name: 'Réessayer' })).toBeVisible();
    await expect(page.getByTestId('async-loading')).toHaveCount(0);
    await expect(page.getByTestId('dashboard-page').getByTestId('async-section')).toHaveAttribute('aria-busy', 'false');
    await expectNoDefaultState(page);

    fail = false;
    await error.getByRole('button', { name: 'Réessayer' }).click();
    await expect(page.getByTestId('dashboard-greeting')).toBeVisible();
    await expect(page.getByTestId('async-error')).toHaveCount(0);
  });

  test('Recording an intervention: the row stays on screen while the page recomputes (no second skeleton)', async ({ page, request }) => {
    const { s, lateId } = await seedHouse(request);
    const hold = holdRequests(page, deviceUrl(lateId));
    await hold.install();
    await openAs(page, s, `/fr/devices/${lateId}`);
    const row = page.getByTestId('maintenance-row').filter({ hasText: 'Entretien annuel' });
    await expect(row).toHaveAttribute('data-status', 'overdue');

    hold.block(); // the next GET of the device (the recompute after the save) is held
    await row.getByTestId('add-intervention').click();
    const post = page.waitForResponse(q => q.url().includes('/interventions') && q.request().method() === 'POST');
    await page.getByTestId('record-modal').getByTestId('record-save').click();
    expect((await post).status()).toBe(201);
    await expect(page.getByTestId('record-modal')).toBeHidden();

    // The reload is in flight: the known values stay, nothing is emptied, no skeleton.
    await expect.poll(() => hold.waiting).toBeGreaterThan(0);
    await expect(row).toBeVisible();
    await expect(row).toContainText('Entretien annuel');
    await expect(page.getByTestId('async-loading')).toHaveCount(0);
    await expect(page.getByTestId('device-page').getByTestId('async-section')).toHaveAttribute('aria-busy', 'false');

    hold.release();
    await expect(row).toHaveAttribute('data-status', 'ok');
    await expect(page.getByTestId('async-loading')).toHaveCount(0);
  });
});
