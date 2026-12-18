import { test, expect, Page } from '@playwright/test';
import { createDevice, createHouse, createType, monthsAgo, openAs, registerUser, Session } from '../fixtures/maintenance-seed';

/**
 * #416 · Mémo d'un entretien: added in the M4 modal, shown on the device page (P10) and on the home page (P07),
 * read in « Intervention enregistrée » (M3, creation), cleared from M4 — and never cleared by logging a maintenance.
 */

const row = (page: Page, name: string) => page.getByTestId('maintenance-row').filter({ hasText: name });

async function seed(request: Parameters<typeof registerUser>[0]) {
  const s = await registerUser(request);
  const houseId = await createHouse(request, s);
  const deviceId = await createDevice(request, s, houseId, { name: 'Poêle à bois', type: 'Poêle à Bois' });
  // Overdue, so it also shows in the tasks to handle on the home page.
  const typeId = await createType(request, s, deviceId, { name: 'Ramonage', lastIntervention: monthsAgo(24) });
  return { s, deviceId, typeId };
}

async function openEdit(page: Page, name: string) {
  await row(page, name).getByTestId('maintenance-row-menu').click();
  await page.getByTestId('menu-edit-type').click();
  return page.getByTestId('type-modal');
}

test.describe('Maintenance memo (#416)', () => {
  test('add → device page and home → « Intervention enregistrée » → clear → gone everywhere', async ({ page, request }) => {
    const { s, deviceId } = await seed(request);
    await openAs(page, s, `/fr/devices/${deviceId}`);
    await expect(page.getByRole('heading', { level: 1, name: 'Poêle à bois' })).toBeVisible();
    await expect(row(page, 'Ramonage').getByTestId('maintenance-row-memo')).toHaveCount(0); // no memo → nothing more

    // Add the memo in M4.
    let modal = await openEdit(page, 'Ramonage');
    // No memo yet: the field and its warning stay behind « + Ajouter un mémo ».
    await expect(modal.getByTestId('type-memo')).toHaveCount(0);
    await expect(modal).not.toContainText('données sensibles');
    await modal.getByTestId('type-memo-add').click();
    const memo = modal.getByTestId('type-memo');
    await expect(memo).toBeFocused();
    await expect(memo).toHaveValue('');
    await expect(memo).toHaveAttribute('placeholder', 'Ex. : acheter un nouveau filtre');
    await expect(modal).toContainText('N\'indiquez pas de données sensibles');
    await memo.fill('Acheter un nouveau filtre\nDemander le contrôle de la hotte');
    await modal.getByTestId('type-save').click();
    await expect(page.getByTestId('toast-changes-saved')).toBeVisible();

    // Device page: the memo is shown as text, line breaks kept.
    const deviceMemo = row(page, 'Ramonage').getByTestId('maintenance-row-memo-text');
    await expect(deviceMemo).toContainText('Acheter un nouveau filtre');
    await expect(deviceMemo).toContainText('Demander le contrôle de la hotte');

    // Home page: same memo on the task row.
    await openAs(page, s, '/fr/dashboard');
    await expect(row(page, 'Ramonage').getByTestId('maintenance-row-memo-text')).toContainText('Acheter un nouveau filtre');

    // « Fait à une autre date… » (M3, creation) shows it read-only, above the fields.
    await row(page, 'Ramonage').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-done-other-date').click();
    const record = page.getByTestId('record-modal');
    await expect(record.getByTestId('record-memo')).toContainText('Acheter un nouveau filtre');
    await expect(record.getByTestId('record-memo').locator('textarea, input')).toHaveCount(0);
    await page.keyboard.press('Escape');

    // Clear it from M4: the memo disappears from the device page and the home page.
    await openAs(page, s, `/fr/devices/${deviceId}`);
    modal = await openEdit(page, 'Ramonage');
    // A type that has a memo opens with the field unfolded.
    await expect(modal.getByTestId('type-memo-add')).toHaveCount(0);
    await expect(modal.getByTestId('type-memo')).toHaveValue('Acheter un nouveau filtre\nDemander le contrôle de la hotte');
    await modal.getByTestId('type-memo').fill('');
    await modal.getByTestId('type-save').click();
    await expect(page.getByTestId('toast-changes-saved')).toBeVisible();
    await expect(row(page, 'Ramonage').getByTestId('maintenance-row-memo')).toHaveCount(0);

    await openAs(page, s, '/fr/dashboard');
    await expect(row(page, 'Ramonage')).toBeVisible();
    await expect(row(page, 'Ramonage').getByTestId('maintenance-row-memo')).toHaveCount(0);
    await row(page, 'Ramonage').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-done-other-date').click();
    await expect(page.getByTestId('record-modal')).toBeVisible();
    await expect(page.getByTestId('record-memo')).toHaveCount(0); // nothing shown without a memo
  });

  test('« C\'est fait » does not clear the memo', async ({ page, request }) => {
    const { s, deviceId } = await seed(request);
    await createType(request, s, deviceId, { name: 'Contrôle pression', periodicity: 'Semestrial', lastIntervention: monthsAgo(12), notes: 'Racheter un manomètre' });
    await openAs(page, s, `/fr/devices/${deviceId}`);

    const r = row(page, 'Contrôle pression');
    await expect(r.getByTestId('maintenance-row-memo-text')).toContainText('Racheter un manomètre');
    await r.getByTestId('mark-done').click();
    await expect(page.getByTestId('toast-recorded')).toBeVisible();
    await expect(r.getByTestId('maintenance-row-memo-text')).toContainText('Racheter un manomètre');
  });

  test('a memo over 2000 characters blocks the save with a message', async ({ page, request }) => {
    const { s, deviceId } = await seed(request);
    await openAs(page, s, `/fr/devices/${deviceId}`);

    const modal = await openEdit(page, 'Ramonage');
    await modal.getByTestId('type-memo-add').click();
    await modal.getByTestId('type-memo').fill('a'.repeat(2001));
    await expect(modal.getByTestId('type-memo-error')).toContainText('2000');
    await expect(modal.getByTestId('type-save')).toBeDisabled();
    await modal.getByTestId('type-memo').fill('a'.repeat(2000));
    await expect(modal.getByTestId('type-memo-error')).toHaveCount(0);
    await expect(modal.getByTestId('type-save')).toBeEnabled();
  });

  test('a long memo is clamped to two lines and unfolds with « Voir plus »', async ({ page, request }) => {
    const { s, deviceId } = await seed(request);
    await createType(request, s, deviceId, { name: 'Filtre', notes: 'Penser à commander le filtre à particules et le joint de porte. '.repeat(6) });
    await openAs(page, s, `/fr/devices/${deviceId}`);

    const toggle = row(page, 'Filtre').getByTestId('maintenance-row-memo-toggle');
    await expect(toggle).toHaveAttribute('aria-expanded', 'false');
    await toggle.click();
    await expect(toggle).toHaveAttribute('aria-expanded', 'true');
    await expect(toggle).toHaveText('Voir moins');
    await toggle.click();
    await expect(toggle).toHaveText('Voir plus');
  });
});
