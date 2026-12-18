import { test, expect, Page } from '@playwright/test';
import { createDevice, createHouse, createType, monthsAgo, openAs, registerUser } from '../fixtures/maintenance-seed';

/**
 * #420 · « Sans période »: a one-off maintenance (batteries, bulbs…) with no rhythm. It never has a due date nor a
 * status — « Dernier : <date> » / « Jamais enregistré » and a neutral badge instead — is listed after the maintenances
 * that have a due date, and leaves the status of the device, the house and the app untouched.
 */

const row = (page: Page, name: string) => page.getByTestId('maintenance-row').filter({ hasText: name });

async function seed(request: Parameters<typeof registerUser>[0]) {
  const s = await registerUser(request);
  const houseId = await createHouse(request, s);
  const deviceId = await createDevice(request, s, houseId, { name: 'Détecteur de fumée', type: 'Détecteur de Fumée' });
  return { s, houseId, deviceId };
}

test.describe('Maintenance without period (#420)', () => {
  test('create from the form → neutral badge → mark as done → « Dernier : … », never overdue', async ({ page, request }) => {
    const { s, deviceId } = await seed(request);
    await openAs(page, s, `/fr/devices/${deviceId}`);
    await expect(page.getByTestId('types-empty')).toBeVisible();

    await page.getByTestId('add-maintenance-type').first().click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Piles du détecteur');
    // The « Planification » line and « Prochaine échéance » are about a period: shown until « Sans période » is chosen.
    await expect(modal.getByTestId('type-schedule-toggle')).toBeVisible();
    await expect(modal.getByTestId('type-next-due')).toBeVisible();
    await expect(modal.getByTestId('type-last')).toHaveCount(0); // « Dernière intervention » is gone from M4 (#470)
    await modal.getByTestId('type-freq-none').click();
    await expect(modal.getByTestId('type-freq-none')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-schedule-toggle')).toHaveCount(0);
    await expect(modal.getByTestId('type-mode-FixedDate')).toHaveCount(0);
    await expect(modal.getByTestId('type-mode-AfterLastTime')).toHaveCount(0);
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    // Both buttons stay offered (« Aucune »): the intervention then gives the « Dernier : date » of the list.
    await expect(modal.getByTestId('type-save-intervention')).toBeEnabled();
    await modal.getByTestId('type-save').click();

    const piles = row(page, 'Piles du détecteur');
    await expect(piles).toBeVisible();
    await expect(piles).toHaveAttribute('data-status', 'none');
    await expect(piles).toContainText('Sans période');
    await expect(piles.getByTestId('maintenance-row-subtitle')).toHaveCount(0);
    await expect(piles).toContainText('Jamais enregistré');
    await expect(piles).not.toContainText(/en retard|dans \d+ j|aujourd'hui/i);

    // « C'est fait »: the record shows as the last one, still no status; the toast has no « Prochaine échéance : … ».
    await piles.getByTestId('mark-done').click();
    const toast = page.getByTestId('toast-recorded');
    await expect(toast).toContainText('Piles du détecteur');
    await expect(toast).not.toContainText('Prochain');
    await expect(piles).toContainText('Dernier :');
    await expect(piles).not.toContainText('Jamais enregistré');
    await expect(piles).toHaveAttribute('data-status', 'none');
    await expect(page.getByTestId('history-row')).toHaveCount(1);
  });

  test('listed after the maintenances with a due date, recorded ones first, and editable back to a period', async ({ page, request }) => {
    const { s, deviceId } = await seed(request);
    await createType(request, s, deviceId, { name: 'Test annuel', periodicity: 'Annual', lastIntervention: monthsAgo(11) });
    await createType(request, s, deviceId, { name: 'Zéro mémoire', periodicity: 'None' });
    await createType(request, s, deviceId, { name: 'Ampoule', periodicity: 'None' });
    await openAs(page, s, `/fr/devices/${deviceId}`);

    // With a due date first, then « Sans période » (never recorded: by name).
    const rows = page.getByTestId('maintenance-row');
    await expect(rows).toHaveCount(3);
    await expect(rows.nth(0)).toContainText('Test annuel');
    await expect(rows.nth(1)).toContainText('Ampoule');
    await expect(rows.nth(2)).toContainText('Zéro mémoire');

    // Recorded ones come before the never recorded ones.
    await row(page, 'Zéro mémoire').getByTestId('mark-done').click();
    await expect(row(page, 'Zéro mémoire')).toContainText('Dernier :');
    await page.reload();
    await expect(rows).toHaveCount(3);
    await expect(rows.nth(1)).toContainText('Zéro mémoire');
    await expect(rows.nth(2)).toContainText('Ampoule');

    // Re-opened on « Sans période », and back to a period.
    await row(page, 'Ampoule').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    const modal = page.getByTestId('type-modal');
    await expect(modal.getByTestId('type-freq-none')).toHaveAttribute('aria-checked', 'true');
    await modal.getByTestId('type-freq-12').click();
    await expect(modal.getByTestId('type-next-due')).toBeVisible(); // never recorded: the API starts it at today + 30 days
    await modal.getByTestId('type-save').click();
    await expect(row(page, 'Ampoule')).not.toContainText('Sans période');
    await expect(row(page, 'Ampoule').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    await expect(row(page, 'Ampoule')).not.toHaveAttribute('data-status', 'none');
  });

  test('a house with only « Sans période » maintenances has no status; the home page lists nothing to handle', async ({ page, request }) => {
    const { s, houseId, deviceId } = await seed(request);
    await createType(request, s, deviceId, { name: 'Piles', periodicity: 'None' });

    await openAs(page, s, `/fr/houses/${houseId}`);
    const device = page.getByTestId('device-row');
    await expect(device).toHaveCount(1);
    await expect(device).toContainText('Sans période');
    await expect(device).not.toContainText(/à jour|en retard|à faire/i);
    await expect(page.getByText(/\d+\/\d+ à jour/)).toHaveCount(0);

    await openAs(page, s, '/fr/dashboard');
    await expect(page.getByTestId('maintenance-row')).toHaveCount(0);
  });
});
