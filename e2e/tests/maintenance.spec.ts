import { test, expect, Page } from '@playwright/test';
import {
  API_URL, createDevice, createHouse, createType, isoDaysAgo, isoDaysAhead, logRecord, monthsAgo, openAs, registerUser, Session,
} from '../fixtures/maintenance-seed';

/**
 * Maintenance flows on P10 (C3 rows, C5 toasts, M3, M4, M6). Data is seeded through the API; the
 * browser only drives the device page.
 */

const row = (page: Page, name: string) => page.getByTestId('maintenance-row').filter({ hasText: name });

async function seedDevice(request: Parameters<typeof registerUser>[0]) {
  const s = await registerUser(request);
  const houseId = await createHouse(request, s);
  const deviceId = await createDevice(request, s, houseId, { name: 'Chaudière gaz', type: 'Chaudière Gaz' });
  return { s, houseId, deviceId };
}

async function openDevice(page: Page, s: Session, deviceId: string) {
  await openAs(page, s, `/fr/devices/${deviceId}`);
  await expect(page.getByRole('heading', { level: 1, name: 'Chaudière gaz' })).toBeVisible();
}

test.describe('Maintenance on the device page (P10)', () => {
  test("C'est fait records today: row up to date, history line, toast with its actions", async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    // Last done two years ago, yearly → overdue.
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastMaintenance: monthsAgo(24) });
    await openDevice(page, s, deviceId);

    const r = row(page, 'Entretien annuel');
    await expect(r).toHaveAttribute('data-status', 'overdue');
    await expect(r).toContainText(/En retard de \d+ j/);
    await expect(r.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    const done = r.getByTestId('mark-done');
    await expect(done).toHaveClass(/hf-btn-primary/); // filled when overdue
    // The month-precision « Dernière intervention » is itself a record (1st of that month).
    await expect(page.getByTestId('history-row')).toHaveCount(1);

    await done.click();

    const toast = page.getByTestId('toast-recorded');
    await expect(toast).toContainText('Intervention enregistrée : Entretien annuel');
    await expect(toast).toContainText(/Prochaine échéance : \p{L}+ \d{4}/u); // « Prochaine échéance : septembre 2027 »
    await expect(toast.getByRole('button', { name: 'Ajouter des détails' })).toBeVisible();
    await expect(toast.getByRole('button', { name: 'Annuler' })).toBeVisible();
    await expect(r).toHaveAttribute('data-status', 'ok');
    await expect(r.getByTestId('mark-done')).toHaveClass(/hf-btn-outline/);
    await expect(page.getByTestId('history-row')).toHaveCount(2); // newest first
    await expect(page.getByTestId('history-row').first()).toContainText('Entretien annuel');
  });

  test('Toast « Annuler » deletes the record just created', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastMaintenance: monthsAgo(24) });
    await openDevice(page, s, deviceId);

    const before = await page.getByTestId('history-row').count();
    await row(page, 'Entretien annuel').getByTestId('mark-done').click();
    await expect(page.getByTestId('history-row')).toHaveCount(before + 1);

    const del = page.waitForResponse(r => r.url().includes('/maintenance-instances/') && r.request().method() === 'DELETE');
    await page.getByTestId('toast-recorded').getByRole('button', { name: 'Annuler' }).click();
    expect((await del).status()).toBe(204);
    await expect(page.getByTestId('history-row')).toHaveCount(before);
    await expect(row(page, 'Entretien annuel')).toHaveAttribute('data-status', 'overdue');
  });

  test('« Ajouter des détails » opens M3 on the new record and saves the details', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastMaintenance: monthsAgo(24) });
    await openDevice(page, s, deviceId);

    await row(page, 'Entretien annuel').getByTestId('mark-done').click();
    await page.getByTestId('toast-recorded').getByRole('button', { name: 'Ajouter des détails' }).click();

    const modal = page.getByTestId('record-modal');
    await expect(modal.getByRole('heading', { name: 'Entretien annuel', exact: true })).toBeVisible();
    await expect(modal.getByTestId('record-delete')).toBeVisible(); // edit mode
    await modal.getByTestId('record-provider').fill('Chauffage Martin');
    await modal.getByTestId('record-cost').fill('120,50');
    await modal.getByTestId('record-save').click();

    await expect(modal).toBeHidden();
    await expect(page.getByTestId('toast-changes-saved')).toHaveText(/Modifications enregistrées/);
    const history = page.getByTestId('history-row').first();
    await expect(history).toContainText('Chauffage Martin');
    await expect(history).toContainText('120,5 €');
    await expect(page.getByTestId('history-total')).toHaveText('Total : 120,5 €');
  });

  test('« Fait à une autre date… » (M3 create): date required and not in the future', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Ramonage', lastMaintenance: { kind: 'Unknown' } });
    await openDevice(page, s, deviceId);

    await row(page, 'Ramonage').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-done-other-date').click();

    const modal = page.getByTestId('record-modal');
    const save = modal.getByTestId('record-save');
    await expect(modal.getByTestId('record-delete')).toHaveCount(0); // create mode
    await expect(save).toBeDisabled(); // empty date

    const tomorrow = new Date();
    tomorrow.setDate(tomorrow.getDate() + 2);
    await modal.getByTestId('record-date').fill(tomorrow.toISOString().split('T')[0]);
    await expect(modal.getByText('La date ne peut pas être dans le futur.')).toBeVisible();
    await expect(save).toBeDisabled();

    await modal.getByTestId('record-date').fill(isoDaysAgo(10));
    await modal.getByTestId('record-provider').fill('Ramoneur Dupont SARL');
    await modal.getByTestId('record-cost').fill('abc');
    await expect(save).toBeDisabled();
    await modal.getByTestId('record-cost').fill('80');
    await modal.getByTestId('record-note').fill('RAS');

    const post = page.waitForResponse(r => r.url().includes('/instances') && r.request().method() === 'POST');
    await save.click();
    expect((await post).status()).toBe(201);
    await expect(page.getByTestId('toast-recorded')).toContainText('Intervention enregistrée : Ramonage');
    await expect(page.getByTestId('history-row').first()).toContainText('Ramoneur Dupont SARL');
    await expect(row(page, 'Ramonage')).toHaveAttribute('data-status', 'ok');
  });

  test('History row → M3 edit; « Supprimer » without confirmation, then « Annuler » restores it', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    const typeId = await createType(request, s, deviceId, { name: 'Entretien annuel' });
    await logRecord(request, s, typeId, { date: isoDaysAgo(40), provider: 'Chauffage Martin', cost: 115 });
    await openDevice(page, s, deviceId);

    await page.getByTestId('history-row').filter({ hasText: 'Chauffage Martin' }).click();
    const modal = page.getByTestId('record-modal');
    await expect(modal.getByTestId('record-provider')).toHaveValue('Chauffage Martin');
    await modal.getByTestId('record-delete').click();

    await expect(modal).toBeHidden();
    await expect(page.getByTestId('confirm-dialog')).toHaveCount(0);
    await expect(page.getByTestId('history-empty')).toHaveText('Aucune intervention enregistrée pour l\'instant.');
    const toast = page.getByTestId('toast-record-deleted');
    await expect(toast).toContainText('Enregistrement supprimé');

    await toast.getByRole('button', { name: 'Annuler' }).click();
    await expect(page.getByTestId('history-row').filter({ hasText: 'Chauffage Martin' })).toBeVisible();
  });

  test('M3 edit clears provider and cost when the fields are emptied', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    const typeId = await createType(request, s, deviceId, { name: 'Entretien annuel' });
    await logRecord(request, s, typeId, { date: isoDaysAgo(40), provider: 'Chauffage Martin', cost: 115 });
    await openDevice(page, s, deviceId);
    await expect(page.getByTestId('history-total')).toHaveText('Total : 115 €');

    await page.getByTestId('history-row').filter({ hasText: 'Chauffage Martin' }).click();
    const modal = page.getByTestId('record-modal');
    await modal.getByTestId('record-provider').fill('');
    await modal.getByTestId('record-cost').fill('');
    const put = page.waitForResponse(r => /\/maintenance-instances\/[a-f0-9-]+$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('record-save').click();
    expect((await put).status()).toBe(200);

    await expect(modal).toBeHidden();
    await expect(page.getByTestId('history-row')).toHaveCount(1);
    await expect(page.getByTestId('history-row')).not.toContainText('Chauffage Martin');
    await expect(page.getByTestId('history-total')).toHaveCount(0);
  });

  test('History is sorted newest first, total hidden when 0', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    const typeId = await createType(request, s, deviceId, { name: 'Entretien annuel' });
    await logRecord(request, s, typeId, { date: isoDaysAgo(400), provider: 'Premier Prestataire' });
    await logRecord(request, s, typeId, { date: isoDaysAgo(20), provider: 'Deuxième Prestataire' });
    await openDevice(page, s, deviceId);

    const rows = page.getByTestId('history-row');
    await expect(rows).toHaveCount(2);
    await expect(rows.nth(0)).toContainText('Deuxième Prestataire');
    await expect(rows.nth(1)).toContainText('Premier Prestataire');
    await expect(page.getByTestId('history-total')).toHaveCount(0);
  });

  test('M4: add a maintenance with a custom frequency and a last maintenance month', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel' });
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await expect(modal.getByRole('heading', { name: 'Nouvel entretien' })).toBeVisible();
    const save = modal.getByTestId('type-save');
    await expect(save).toBeDisabled(); // name required
    await expect(modal.getByTestId('type-freq-12')).toHaveAttribute('aria-checked', 'true'); // 1 an by default

    await modal.getByTestId('type-name').fill('Contrôle pression');
    await modal.getByTestId('type-freq-other').click();
    await expect(save).toBeDisabled(); // « Autre » without n
    await modal.getByTestId('type-custom-count').fill('18');

    // « Dernière intervention »: « Date précise » opens an empty date field and blocks the form until it is set.
    const lastDate = `${new Date().getFullYear() - 1}-03-14`;
    await modal.getByTestId('type-last-date-choice').click();
    await expect(modal.getByTestId('type-last-hint')).toHaveText('Choisissez la date');
    await expect(save).toBeDisabled();
    await modal.getByTestId('type-last-date').fill(lastDate);
    await expect(modal.getByTestId('type-last-hint')).toHaveCount(0);
    await expect(save).toBeEnabled();

    const post = page.waitForResponse(r => r.url().includes('/maintenance-types') && r.request().method() === 'POST');
    await save.click();
    const body = (await post).request().postDataJSON();
    expect(body).toMatchObject({ name: 'Contrôle pression', periodicity: 'Custom', customMonths: 18,
      lastMaintenance: { kind: 'Date', date: lastDate } });

    await expect(modal).toBeHidden();
    await expect(row(page, 'Contrôle pression').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 18 mois');
    // The last maintenance is a record on the exact day.
    await expect(page.getByTestId('history-row').filter({ hasText: 'Contrôle pression' })).toHaveCount(1);
  });

  test('M4 « Dernière intervention »: « Je ne sais pas » by default, « Date précise » opens an empty date field, an old date is overdue', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    const save = modal.getByTestId('type-save');
    await modal.getByTestId('type-name').fill('Détartrage');

    // Two choices, « Je ne sais pas » by default, no date field, no « Plus ancien », no Mois/Année lists.
    await expect(modal.getByRole('radiogroup', { name: 'Dernière intervention' })).toBeVisible();
    await expect(modal.getByRole('radiogroup', { name: 'Dernière intervention' }).getByRole('radio')).toHaveCount(2);
    await expect(modal.getByTestId('type-last-unknown')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-last-date-choice')).toHaveAttribute('aria-checked', 'false');
    await expect(modal.getByTestId('type-last-date')).toHaveCount(0);
    await expect(modal.getByTestId('type-last-older')).toHaveCount(0);
    await expect(modal.getByTestId('type-last-month')).toHaveCount(0);
    await expect(modal.getByTestId('type-last-year')).toHaveCount(0);

    // « Date précise » opens the date field, empty (nothing pre-filled): saving is blocked.
    await modal.getByTestId('type-last-date-choice').click();
    await expect(modal.getByTestId('type-last-date-choice')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-last-date')).toHaveValue('');
    await expect(modal.getByTestId('type-last-date')).toHaveAttribute('aria-label', 'Date de la dernière intervention');
    await expect(modal.getByTestId('type-last-hint')).toHaveText('Choisissez la date');
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    await expect(save).toBeDisabled();

    // A future date is refused.
    await modal.getByTestId('type-last-date').fill(isoDaysAhead(3));
    await expect(modal.getByTestId('type-last-hint')).toHaveText('La date ne peut pas être dans le futur');
    await expect(save).toBeDisabled();

    // A valid date: « Prochaine échéance : … » shows, saving is enabled.
    await modal.getByTestId('type-last-date').fill(isoDaysAgo(10));
    await expect(modal.getByTestId('type-last-hint')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toContainText('Prochaine échéance');
    await expect(save).toBeEnabled();

    // Back to « Je ne sais pas »: the field is hidden and the date forgotten.
    await modal.getByTestId('type-last-unknown').click();
    await expect(modal.getByTestId('type-last-date')).toHaveCount(0);
    await expect(save).toBeEnabled();
    await modal.getByTestId('type-last-date-choice').click();
    await expect(modal.getByTestId('type-last-date')).toHaveValue('');
    await expect(save).toBeDisabled();

    // An old date (yearly, last done two years ago): overdue by the usual rule.
    await modal.getByTestId('type-last-date').fill(isoDaysAgo(730));
    await save.click();
    await expect(modal).toBeHidden();
    await expect(row(page, 'Détartrage')).toHaveAttribute('data-status', 'overdue');
  });

  test('M4 edit changes the frequency; M6 deletes the maintenance', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel' });
    await createType(request, s, deviceId, { name: 'Contrôle pression', periodicity: 'Semestrial' });
    await openDevice(page, s, deviceId);

    await row(page, 'Contrôle pression').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    const modal = page.getByTestId('type-modal');
    await expect(modal.getByRole('heading', { name: "Modifier l'entretien" })).toBeVisible();
    await expect(modal.getByTestId('type-freq-6')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-last-unknown')).toHaveCount(0); // creation only
    await modal.getByTestId('type-freq-24').click();
    await modal.getByTestId('type-save').click();
    await expect(page.getByTestId('toast-changes-saved')).toBeVisible();
    await expect(row(page, 'Contrôle pression').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 2 ans');

    await row(page, 'Contrôle pression').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-delete-type').click();
    const dialog = page.getByTestId('type-delete-dialog');
    await expect(dialog.getByRole('heading', { name: 'Supprimer Contrôle pression ?' })).toBeVisible();
    // No history yet: the zero-record variant, not « Son historique (0 enregistrement)… ».
    await expect(dialog).toContainText('Cet entretien sera supprimé définitivement.');
    await expect(dialog).not.toContainText('enregistrement');
    await expect(dialog.getByRole('button', { name: 'Annuler' })).toBeFocused();
    await dialog.getByTestId('confirm-action').click();

    await expect(page.getByTestId('toast-deleted')).toHaveText(/Contrôle pression supprimé/);
    await expect(row(page, 'Contrôle pression')).toHaveCount(0);
    await expect(row(page, 'Entretien annuel')).toHaveCount(1);
  });

  test('M4 « À date fixe »: create a monthly type on the 1st, record early, switch back to « Après la dernière fois »', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel' }); // « Après la dernière fois », unchanged
    await openDevice(page, s, deviceId);

    // Today in Paris, and the 1st of this month / of the next one (UTC midnights, as the API returns them).
    const [y, m, d] = new Date().toLocaleDateString('en-CA', { timeZone: 'Europe/Paris' }).split('-').map(Number);
    const lastDone = `${y}-${String(m).padStart(2, '0')}-01`; // the 1st of this month: covers this month's occurrence
    const first = (offset: number) => new Date(Date.UTC(y, m - 1 + offset, 1));
    const iso = (date: Date) => date.toISOString().replace('.000Z', 'Z');
    const dueFromApi = async () => {
      const res = await request.get(`${API_URL}/api/v1/devices/${deviceId}/maintenance-types`, {
        headers: { Authorization: `Bearer ${s.token}` },
      });
      const type = (await res.json()).find((t: { name: string }) => t.name === 'Relevé compteur');
      return type.nextDueDate as string;
    };

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Relevé compteur');
    // Both modes are described; « Après la dernière fois » is the default.
    await expect(modal.getByTestId('type-mode-AfterLastTime')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-mode-FixedDate')).toContainText("L'entretien revient toujours à la même date du calendrier");
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);

    // « Fréquence » comes first, « Planification » under it (every frequency but « Aucune »).
    const freqBox = await modal.getByTestId('type-freq-12').boundingBox();
    const modeBox = await modal.getByTestId('type-mode-FixedDate').boundingBox();
    expect(freqBox!.y).toBeLessThan(modeBox!.y);
    await modal.getByTestId('type-mode-FixedDate').click();
    await expect(modal.getByTestId('type-anchor')).toBeVisible();
    // « 2 ans » offers the mode too, and every frequency but 1 mois takes one date picker (no day / month / year fields).
    await modal.getByTestId('type-freq-24').click();
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-anchor-date')).toBeVisible();
    await expect(modal.getByTestId('type-anchor-day')).toHaveCount(0);
    await modal.getByTestId('type-freq-12').click();
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-anchor-date')).toBeVisible();
    await modal.getByTestId('type-mode-AfterLastTime').click();
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);
    await modal.getByTestId('type-mode-FixedDate').click();
    await modal.getByTestId('type-freq-1').click();
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveAttribute('aria-checked', 'true'); // kept across 1 mois…1 an
    await expect(modal.getByTestId('type-anchor-date')).toHaveCount(0); // the day of the month alone in monthly
    await expect(modal.getByTestId('type-anchor-day')).toBeVisible();
    await modal.getByTestId('type-last-date-choice').click();
    await modal.getByTestId('type-last-date').fill(lastDone);

    // No day: the error shows under the field and nothing is sent.
    let posted = false;
    page.on('request', r => { if (r.method() === 'POST' && r.url().includes('/maintenance-types')) posted = true; });
    await modal.getByTestId('type-save').click();
    await expect(modal.getByTestId('type-anchor-day-error')).toHaveText('Indiquez le jour du mois.');
    expect(posted).toBe(false);

    await modal.getByTestId('type-anchor-day').fill('1');
    await expect(modal.getByTestId('type-anchor-day-error')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toContainText('Prochaine échéance');

    const post = page.waitForResponse(r => r.url().includes('/maintenance-types') && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({
      name: 'Relevé compteur', periodicity: 'Monthly', scheduleMode: 'FixedDate', anchorDay: 1,
      lastMaintenance: { kind: 'Date', date: lastDone },
    });
    await expect(modal).toBeHidden();

    const fixedRow = row(page, 'Relevé compteur');
    await expect(fixedRow.getByTestId('maintenance-row-subtitle')).toHaveText('Le 1er de chaque mois');
    await expect(fixedRow.getByTestId('maintenance-row-fixed-badge')).toHaveText('À date fixe');
    // The record on the 1st of this month covers it: next due date = the 1st of next month.
    expect(await dueFromApi()).toBe(iso(first(1)));
    // « Après la dernière fois »: no badge, same wording as before.
    await expect(row(page, 'Entretien annuel').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    await expect(row(page, 'Entretien annuel').getByTestId('maintenance-row-fixed-badge')).toHaveCount(0);

    // « C'est fait » today: the occurrence nearest to today is covered, the due date stays on the grid (a 1st).
    await fixedRow.getByTestId('mark-done').click();
    await expect(page.getByTestId('toast-recorded')).toBeVisible();
    const daysInMonth = new Date(Date.UTC(y, m, 0)).getUTCDate();
    const covered = d - 1 < daysInMonth - d + 1 ? first(0) : first(1);
    await expect.poll(dueFromApi).toBe(iso(new Date(Date.UTC(covered.getUTCFullYear(), covered.getUTCMonth() + 1, 1))));

    // Edit: the mode and the anchor are pre-filled; going back to « Après la dernière fois » drops the badge.
    await fixedRow.getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-anchor-day')).toHaveValue('1');
    await expect(modal.getByTestId('type-freq-1')).toHaveAttribute('aria-checked', 'true');
    await modal.getByTestId('type-mode-AfterLastTime').click();
    const put = page.waitForResponse(r => /\/maintenance-types\/[a-f0-9-]+$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('type-save').click();
    expect((await put).request().postDataJSON()).toMatchObject({ scheduleMode: 'AfterLastTime', anchorDay: null });
    await expect(page.getByTestId('toast-changes-saved')).toBeVisible();
    await expect(fixedRow.getByTestId('maintenance-row-fixed-badge')).toHaveCount(0);
    await expect(fixedRow.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les mois');
  });

  test('M4 « Fréquence » then « Planification »: monthly after the last time, and the right frequency when editing', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Mensuel', periodicity: 'Monthly' });
    await createType(request, s, deviceId, { name: 'Annuel perso', periodicity: 'Custom', customMonths: 12 });
    await createType(request, s, deviceId, { name: 'Dix-huit mois', periodicity: 'Custom', customMonths: 18 });
    await createType(request, s, deviceId, { name: 'Sans période', periodicity: 'None' });
    await openDevice(page, s, deviceId);
    const modal = page.getByTestId('type-modal');
    const edit = async (name: string) => {
      await row(page, name).getByTestId('maintenance-row-menu').click();
      await page.getByTestId('menu-edit-type').click();
      await expect(modal).toBeVisible();
    };
    const close = async () => { await page.keyboard.press('Escape'); await expect(modal).toBeHidden(); };

    // 1 mois, after the last time: « 1 mois » (not « Autre »), planification visible.
    await edit('Mensuel');
    await expect(modal.getByTestId('type-freq-1')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-mode-AfterLastTime')).toHaveAttribute('aria-checked', 'true');
    await close();
    // A custom 12 months opens on « 1 an ».
    await edit('Annuel perso');
    await expect(modal.getByTestId('type-freq-12')).toHaveAttribute('aria-checked', 'true');
    await close();
    // Any other duration: « Autre » with the count and the unit; planification offered, after the last time.
    await edit('Dix-huit mois');
    await expect(modal.getByTestId('type-freq-other')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-custom-count')).toHaveValue('18');
    await expect(modal.getByTestId('type-mode-AfterLastTime')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-mode-FixedDate')).toBeVisible();
    await close();
    // « Aucune » (« Sans période ») is a choice of the control; no planification.
    await edit('Sans période');
    await expect(modal.getByTestId('type-freq-none')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveCount(0);
    await close();

    // Creating a 1 mois type after the last time sends Monthly, with no anchor.
    await page.getByTestId('add-maintenance-type').click();
    await modal.getByTestId('type-name').fill('Filtre');
    await modal.getByTestId('type-freq-1').click();
    await expect(modal.getByTestId('type-mode-AfterLastTime')).toHaveAttribute('aria-checked', 'true');
    const post = page.waitForResponse(r => r.url().includes('/maintenance-types') && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({ name: 'Filtre', periodicity: 'Monthly', scheduleMode: 'AfterLastTime', anchorDay: null });
  });

  // « À date fixe » with the date picker (#463): one date for every frequency but 1 mois.
  test('M4 « À date fixe » 2 ans: one date picker, the year sets the phase, the grid is sent and reopens as saved', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Contrôle du circuit');
    await modal.getByTestId('type-freq-24').click();
    await modal.getByTestId('type-mode-FixedDate').click();
    // Empty at first; no month nor year field; saving is refused until a date is chosen.
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('');
    await expect(modal.getByTestId('type-anchor-date')).toHaveAttribute('aria-label', 'Date de la première échéance');
    await expect(modal.getByTestId('type-anchor-date')).toHaveAttribute('min', '2000-01-01');
    await expect(modal.getByTestId('type-anchor-month')).toHaveCount(0);
    await expect(modal.getByTestId('type-anchor-year')).toHaveCount(0);
    let posted = false;
    page.on('request', r => { if (r.method() === 'POST' && r.url().includes('/maintenance-types')) posted = true; });
    await modal.getByTestId('type-save').click();
    await expect(modal.getByTestId('type-anchor-date-error')).toHaveText('Choisissez la date');
    expect(posted).toBe(false);

    // Before 2000 the API would refuse the year: the picker says so.
    await modal.getByTestId('type-anchor-date').fill('1999-10-01');
    await modal.getByTestId('type-save').click();
    await expect(modal.getByTestId('type-anchor-date-error')).toContainText('La date doit être comprise');
    expect(posted).toBe(false);

    // 2 ans: the year counts.
    await modal.getByTestId('type-anchor-date').fill('2031-11-01');
    await expect(modal.getByTestId('type-anchor-date-error')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toContainText('Prochaine échéance');

    const post = page.waitForResponse(r => r.url().includes('/maintenance-types') && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({
      name: 'Contrôle du circuit', periodicity: 'Biennial', scheduleMode: 'FixedDate', anchorDay: 1, anchorMonth: 11, anchorYear: 2031,
    });
    await expect(modal).toBeHidden();
    const created = row(page, 'Contrôle du circuit');
    await expect(created.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 2 ans, à partir du 1er novembre 2031');
    await expect(created.getByTestId('maintenance-row-fixed-badge')).toHaveText('À date fixe');

    // Reopened as saved: the date picker shows the stored reference date.
    await created.getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-freq-24')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2031-11-01');
    // The frequency changes, the date stays: « 1 an » only keeps the day and the month (no year sent).
    await modal.getByTestId('type-freq-12').click();
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2031-11-01');
    await modal.getByTestId('type-anchor-date').fill('2026-12-01');
    const put = page.waitForResponse(r => /\/maintenance-types\/[a-f0-9-]+$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('type-save').click();
    expect((await put).request().postDataJSON()).toMatchObject({
      periodicity: 'Annual', scheduleMode: 'FixedDate', anchorDay: 1, anchorMonth: 12, anchorYear: null,
    });
    await expect(page.getByTestId('toast-changes-saved')).toBeVisible();
    await expect(created.getByTestId('maintenance-row-subtitle')).toHaveText('Chaque année le 1er décembre');
  });

  test('M4 « À date fixe » 1 an: the year of the picked date does not change the grid, and switching frequency keeps or drops the date', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Ramonage');
    await modal.getByTestId('type-mode-FixedDate').click(); // 1 an (default)
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('');
    await modal.getByTestId('type-anchor-date').fill('2026-10-01');
    // 1 an → 6 mois → 2 ans: the date stays.
    await modal.getByTestId('type-freq-6').click();
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2026-10-01');
    await modal.getByTestId('type-freq-24').click();
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2026-10-01');
    // → 1 mois: the day of the date is taken; back to another frequency: the date field is empty.
    await modal.getByTestId('type-freq-1').click();
    await expect(modal.getByTestId('type-anchor-day')).toHaveValue('1');
    await expect(modal.getByTestId('type-anchor-date')).toHaveCount(0);
    await modal.getByTestId('type-freq-12').click();
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('');
    await modal.getByTestId('type-anchor-date').fill('2027-10-01');

    const post = page.waitForResponse(r => r.url().includes('/maintenance-types') && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({
      name: 'Ramonage', periodicity: 'Annual', scheduleMode: 'FixedDate', anchorDay: 1, anchorMonth: 10, anchorYear: null,
    });
    await expect(modal).toBeHidden();
    const created = row(page, 'Ramonage');
    await expect(created.getByTestId('maintenance-row-subtitle')).toHaveText('Chaque année le 1er octobre');

    // Reopened: the next occurrence of the grid. Saving the name alone sends the stored anchor again.
    await created.getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    const value = await modal.getByTestId('type-anchor-date').inputValue();
    expect(value).toMatch(/^\d{4}-10-01$/);
    await modal.getByTestId('type-name').fill('Ramonage du conduit');
    const put = page.waitForResponse(r => /\/maintenance-types\/[a-f0-9-]+$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('type-save').click();
    expect((await put).request().postDataJSON()).toMatchObject({ anchorDay: 1, anchorMonth: 10, anchorYear: null });
  });

  test('M4 « À date fixe » edit without touching the date keeps an anchor on the 31st', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Relevé trimestriel');
    await modal.getByTestId('type-freq-3').click();
    await modal.getByTestId('type-mode-FixedDate').click();
    await modal.getByTestId('type-anchor-date').fill('2026-01-31');
    const post = page.waitForResponse(r => r.url().includes('/maintenance-types') && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({ periodicity: 'Quarterly', anchorDay: 31, anchorMonth: 1, anchorYear: null });
    await expect(modal).toBeHidden();

    // The picker reopens on the next occurrence (the 30th in April, the 31st in July…): saving the name alone must not move the anchor.
    const created = row(page, 'Relevé trimestriel');
    await created.getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-anchor-date')).not.toHaveValue('');
    await modal.getByTestId('type-memo').fill('Compteur du garage');
    const put = page.waitForResponse(r => /\/maintenance-types\/[a-f0-9-]+$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('type-save').click();
    expect((await put).request().postDataJSON()).toMatchObject({ anchorDay: 31, anchorMonth: 1, anchorYear: null });
  });

  test('M4 « À date fixe » Autre: every n months from a first occurrence, and the frequency back to « Aucune » forgets the schedule', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Filtre à air');
    await modal.getByTestId('type-freq-other').click();
    // « Autre » needs its interval before a calendar grid makes sense.
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveCount(0);
    await modal.getByTestId('type-custom-count').fill('18');
    await expect(modal.getByTestId('type-mode-AfterLastTime')).toHaveAttribute('aria-checked', 'true');
    await modal.getByTestId('type-mode-FixedDate').click();
    await expect(modal.getByTestId('type-anchor-date')).toBeVisible();
    await modal.getByTestId('type-anchor-date').fill('2026-01-15');

    // Back to « Aucune »: no schedule, no anchor, no year; « Autre » again keeps nothing of it.
    await modal.getByTestId('type-freq-none').click();
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveCount(0);
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);
    await modal.getByTestId('type-freq-other').click();
    await modal.getByTestId('type-custom-count').fill('18');
    await expect(modal.getByTestId('type-mode-AfterLastTime')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);

    await modal.getByTestId('type-mode-FixedDate').click();
    await modal.getByTestId('type-anchor-date').fill('2026-01-15');
    const post = page.waitForResponse(r => r.url().includes('/maintenance-types') && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({
      name: 'Filtre à air', periodicity: 'Custom', customMonths: 18, scheduleMode: 'FixedDate', anchorDay: 15, anchorMonth: 1, anchorYear: 2026,
    });
    await expect(modal).toBeHidden();
    await expect(row(page, 'Filtre à air').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 18 mois, à partir du 15 janvier 2026');

    // « Aucune » sent from a form that had a schedule: nothing of the period goes along.
    await page.getByTestId('add-maintenance-type').click();
    await modal.getByTestId('type-name').fill('Piles');
    await modal.getByTestId('type-freq-24').click();
    await modal.getByTestId('type-mode-FixedDate').click();
    await modal.getByTestId('type-anchor-date').fill('2027-10-01');
    await modal.getByTestId('type-freq-none').click();
    const postNone = page.waitForResponse(r => r.url().includes('/maintenance-types') && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await postNone).request().postDataJSON()).toMatchObject({
      periodicity: 'None', scheduleMode: 'AfterLastTime', anchorDay: null, anchorMonth: null, anchorYear: null,
    });
  });

  test('M4 reopens an existing 2 ans / Autre « À date fixe » type with its frequency and reference date', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, {
      name: 'Circuit', periodicity: 'Biennial', scheduleMode: 'FixedDate', anchorDay: 10, anchorMonth: 3, anchorYear: 2028,
    });
    await createType(request, s, deviceId, {
      name: 'Filtre', periodicity: 'Custom', customMonths: 18, scheduleMode: 'FixedDate', anchorDay: 15, anchorMonth: 1, anchorYear: 2026,
    });
    await openDevice(page, s, deviceId);
    await expect(row(page, 'Circuit').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 2 ans, à partir du 10 mars 2028');
    await expect(row(page, 'Filtre').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 18 mois, à partir du 15 janvier 2026');

    const modal = page.getByTestId('type-modal');
    await row(page, 'Circuit').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-freq-24')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2028-03-10');
    await page.keyboard.press('Escape');
    await expect(modal).toBeHidden();

    await row(page, 'Filtre').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-freq-other')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-custom-count')).toHaveValue('18');
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2026-01-15');
  });

  // « Fréquence »: the seven choices stay on ONE line, readable, 44 px tall, from 320 px up, in French and in English.
  for (const locale of ['fr', 'en']) {
    for (const width of [320, 360, 375, 768, 1280]) {
      test(`M4 « Fréquence » on one line at ${width} px (${locale})`, async ({ page, request }) => {
        await page.setViewportSize({ width, height: 800 });
        const { s, deviceId } = await seedDevice(request);
        await openAs(page, s, `/${locale}/devices/${deviceId}`);
        await expect(page.getByTestId('add-maintenance-type')).toBeVisible();
        await page.getByTestId('add-maintenance-type').click();
        const control = page.getByTestId('type-modal').getByTestId('type-freq');
        await expect(control).toBeVisible();

        const m = await control.evaluate(el => {
          const segs = [...el.querySelectorAll<HTMLElement>('[role="radio"]')];
          const boxes = segs.map(b => b.getBoundingClientRect());
          return {
            count: segs.length,
            tops: boxes.map(b => Math.round(b.top)),
            heights: boxes.map(b => b.height),
            // The label must fit inside its own segment (a centred overflow is not reported by scrollWidth: measure the text).
            clipped: segs.filter(b => {
              const range = document.createRange();
              range.selectNodeContents(b);
              return range.getBoundingClientRect().width > b.clientWidth + 0.5;
            }).map(b => b.textContent),
            groupOverflows: el.scrollWidth > el.clientWidth + 1,
          };
        });
        expect(m.count).toBe(7);
        expect(new Set(m.tops).size).toBe(1); // one line
        expect(Math.min(...m.heights)).toBeGreaterThanOrEqual(43.5); // 44 px touch target
        expect(m.clipped).toEqual([]); // nothing truncated
        expect(m.groupOverflows).toBe(false);
        expect(Math.max(...m.heights)).toBeLessThanOrEqual(44.5); // no label wraps (a second line would make the segment taller)
      });
    }
  }

  test('Mobile: status under the subtitle, 44 px button, toast with « Ajouter des détails »', async ({ page, request }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastMaintenance: monthsAgo(24) });
    await openDevice(page, s, deviceId);

    const r = row(page, 'Entretien annuel');
    // P10: the ⋯ menu stays visible on mobile (specs/ux README §6), 32 × 44 touch target.
    const menu = r.getByTestId('maintenance-row-menu');
    await expect(menu).toBeVisible();
    expect((await menu.boundingBox())!.height).toBeGreaterThanOrEqual(44);
    await menu.focus();
    await page.keyboard.press('Enter');
    await expect(page.getByTestId('menu-done-other-date')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.getByTestId('menu-done-other-date')).toHaveCount(0);

    const box = await r.getByTestId('mark-done').boundingBox();
    expect(box!.height).toBeGreaterThanOrEqual(44);

    await r.getByTestId('mark-done').click();
    const toast = page.getByTestId('toast-recorded');
    await expect(toast).toContainText('Intervention enregistrée : Entretien annuel');
    // Decision 20 (specs/ux README §6): on mobile « Ajouter des détails » is the path to another date.
    await expect(toast.getByRole('button', { name: 'Ajouter des détails' })).toBeVisible();
    await expect(toast.getByRole('button', { name: 'Annuler' })).toBeVisible();
  });
});
