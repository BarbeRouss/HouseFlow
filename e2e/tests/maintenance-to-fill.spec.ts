import { test, expect, Page } from '@playwright/test';
import {
  createDevice, createHouse, createType, listMaintenances, openAs, registerUser, Session,
} from '../fixtures/maintenance-seed';

/**
 * #478 « Pas de date d'échéance devinée » : an entretien with a period, « Après la dernière fois » and no intervention is
 * « À renseigner » — no due date, no status, left out of the counters and of the home page task list. Recording an intervention
 * gives it a due date. A « À date fixe » entretien without intervention follows its grid from today (today included).
 * Data is seeded through the API; the browser drives the device page.
 */

const row = (page: Page, name: string) => page.getByTestId('maintenance-row').filter({ hasText: name });

/** A due cell worded by R4: « Dans 12 j » or « Septembre 2027 ». */
const RELATIVE_DUE = /(Dans \d+ j|\p{L}+ \d{4})/u;

/** The UTC day, which the API uses as `today` when the caller sends none. */
const todayUtc = () => new Date().toISOString().slice(0, 10);

const addDays = (iso: string, days: number) => {
  const d = new Date(`${iso}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
};

async function seedDevice(request: Parameters<typeof registerUser>[0]) {
  const s = await registerUser(request);
  const houseId = await createHouse(request, s);
  const deviceId = await createDevice(request, s, houseId, { name: 'Chaudière gaz', type: 'Chaudière Gaz' });
  return { s, houseId, deviceId };
}

async function openDevice(page: Page, s: Session, deviceId: string, locale = 'fr') {
  await openAs(page, s, `/${locale}/devices/${deviceId}`);
  await expect(page.getByRole('heading', { level: 1, name: 'Chaudière gaz' })).toBeVisible();
}

test.describe('« À renseigner » — no guessed due date (#478)', () => {
  test('Created in the UI without intervention: neutral « À renseigner », no status, out of the counters and the home page', async ({ page, request }) => {
    const { s, houseId, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Détartrage');
    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    const body = (await post).request().postDataJSON();
    expect(body).toMatchObject({ name: 'Détartrage', intervalMonths: 12, scheduleMode: 'AfterLastTime' });
    expect(body.lastInterventionDate ?? null).toBeNull(); // no date is sent, so none is guessed
    await expect(modal).toBeHidden();

    // P10: the interval words stay, the due cell is a neutral « À renseigner », and the row has no status.
    const r = row(page, 'Détartrage');
    await expect(r).toBeVisible();
    await expect(r).toHaveAttribute('data-status', 'none');
    await expect(r.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    await expect(r).toContainText('À renseigner');
    await expect(r).not.toContainText(/en retard|à faire|à jour|dans \d+ j/i);
    await expect(page.getByTestId('history-row')).toHaveCount(0);

    // The API agrees: no due date, no status.
    const [type] = await listMaintenances(request, s, deviceId);
    expect(type.name).toBe('Détartrage');
    expect(type.nextDueDate ?? null).toBeNull();
    expect(type.status).toBe('to_fill');

    // Out of the counters and of the lists: the house has no status, the home page has no task.
    await openAs(page, s, `/fr/houses/${houseId}`);
    const device = page.getByTestId('device-row');
    await expect(device).toHaveCount(1);
    await expect(device).not.toContainText(/à jour|en retard|à faire/i);
    await expect(page.getByText(/\d+\/\d+ à jour/)).toHaveCount(0);
    // #510: not « Sans période » — the device (P09) and the house (P08) both say « À renseigner », desktop and mobile.
    await expect(device.getByTestId('device-row-no-status').filter({ visible: true })).toHaveText('À renseigner');
    await expect(device).not.toContainText(/Sans période|Aucun entretien/);
    await page.setViewportSize({ width: 360, height: 740 });
    await expect(device.getByTestId('device-row-no-status').filter({ visible: true })).toHaveText('À renseigner');
    await expect(device).not.toContainText(/Sans période|Aucun entretien/);
    await page.setViewportSize({ width: 1280, height: 800 });

    await openAs(page, s, '/fr/houses');
    const card = page.getByTestId('house-card');
    await expect(card).toHaveCount(1);
    await expect(card.getByTestId('house-card-no-status')).toHaveText('À renseigner');
    await expect(card).not.toContainText('Aucun entretien');

    await openAs(page, s, '/fr/dashboard');
    await expect(page.getByTestId('dashboard-greeting')).toHaveText('Bonjour Maint');
    // #481: the type is listed apart under « À renseigner (1) », and nowhere among the tasks to handle.
    await expect(page.getByTestId('dashboard-tasks')).toHaveCount(0);
    await expect(page.getByTestId('dashboard-to-fill').getByTestId('maintenance-row')).toHaveCount(1);
    await expect(page.getByTestId('maintenance-row')).toHaveCount(1);
  });

  test('« To fill in » in English', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Descaling' });
    await openDevice(page, s, deviceId, 'en');

    const r = row(page, 'Descaling');
    await expect(r).toHaveAttribute('data-status', 'none');
    await expect(r).toContainText('To fill in');
    await expect(r).not.toContainText('À renseigner');
  });

  test("« Ajouter une intervention » on an « À renseigner » entretien computes its due date", async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel' }); // no intervention
    await openDevice(page, s, deviceId);

    const r = row(page, 'Entretien annuel');
    await expect(r).toHaveAttribute('data-status', 'none');
    await expect(r).toContainText('À renseigner');

    await r.getByTestId('add-intervention').click();
    await page.getByTestId('record-save').click(); // M3 is prefilled with today
    const toast = page.getByTestId('toast-recorded');
    await expect(toast).toContainText('Intervention enregistrée');
    await expect(toast).toContainText('Prochaine échéance :');

    // Done today, yearly: a real due date a year ahead, a status, no more « À renseigner ».
    await expect(r).toHaveAttribute('data-status', 'ok');
    await expect(r).not.toContainText('À renseigner');
    await expect(r).toContainText(RELATIVE_DUE);
    await expect(page.getByTestId('history-row')).toHaveCount(1);

    const [type] = await listMaintenances(request, s, deviceId);
    expect(type.nextDueDate).toMatch(/^\d{4}-\d{2}-\d{2}$/);
    expect(type.nextDueDate! > addDays(todayUtc(), 300)).toBe(true);
    expect(type.status).toBe('up_to_date');
  });

  test('Created with « Ajouter l\'entretien et encoder une intervention »: the intervention gives the due date', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Ramonage');
    await modal.getByTestId('type-save-intervention').click();
    const record = page.getByTestId('record-modal');
    await expect(record).toBeVisible();
    await record.getByTestId('record-date').fill(addDays(todayUtc(), -10));
    await record.getByTestId('record-save').click();
    await expect(record).toBeHidden();

    const r = row(page, 'Ramonage');
    await expect(r).not.toHaveAttribute('data-status', 'none');
    await expect(r).not.toContainText('À renseigner');
    await expect(r).toContainText(RELATIVE_DUE);
  });

  test('« À date fixe » without intervention: the first date of the grid on or after today (today included), never late', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    const today = todayUtc();
    const day = Number(today.slice(8, 10));

    // Monthly, on today's day of the month: today is on the grid, so it is the first date (no guess, no catch-up).
    await createType(request, s, deviceId, {
      name: 'Relevé compteur', intervalMonths: 1, scheduleMode: 'FixedDate', anchorDay: day,
    });
    // Yearly, anchored on a day about three months ago: that date only fixes the grid; the entretien is not late.
    const past = addDays(today, -90);
    await createType(request, s, deviceId, {
      name: 'Ramonage', intervalMonths: 12, scheduleMode: 'FixedDate',
      anchorDay: Number(past.slice(8, 10)), anchorMonth: Number(past.slice(5, 7)),
    });

    const types = await listMaintenances(request, s, deviceId);
    const monthly = types.find(t => t.name === 'Relevé compteur')!;
    expect(monthly.nextDueDate).toBe(today);
    expect(monthly.status).not.toBe('overdue');
    expect(monthly.status).not.toBe('to_fill');
    const yearly = types.find(t => t.name === 'Ramonage')!;
    expect(yearly.nextDueDate).not.toBeNull();
    expect(yearly.nextDueDate! >= today).toBe(true);
    expect(yearly.nextDueDate! <= addDays(today, 366)).toBe(true);
    expect(yearly.status).not.toBe('overdue');
    expect(yearly.status).not.toBe('to_fill');

    // In the UI: a due date, a status other than « En retard », and never « À renseigner ».
    await openDevice(page, s, deviceId);
    for (const name of ['Relevé compteur', 'Ramonage']) {
      const r = row(page, name);
      await expect(r).toBeVisible();
      await expect(r).not.toHaveAttribute('data-status', 'overdue');
      await expect(r).not.toHaveAttribute('data-status', 'none');
      await expect(r).not.toContainText('En retard');
      await expect(r).not.toContainText('À renseigner');
    }
  });
});
