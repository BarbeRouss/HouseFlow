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
    // The schedule mode and the anchor are about a period: shown until « Sans période » is chosen. « Prochaine échéance » needs « À date fixe » (#492).
    await expect(modal.getByTestId('type-mode')).toBeVisible();
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await modal.getByTestId('type-anchor-date').fill('2030-10-01');
    await expect(modal.getByTestId('type-next-due')).toBeVisible();
    await modal.getByTestId('type-mode').selectOption('AfterLastTime');
    await modal.getByTestId('type-freq').selectOption('none');
    await expect(modal.getByTestId('type-freq')).toHaveValue('none');
    await expect(modal.getByTestId('type-mode')).toHaveCount(0);
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    await modal.getByTestId('type-save').click();

    const piles = row(page, 'Piles du détecteur');
    await expect(piles).toBeVisible();
    await expect(piles).toHaveAttribute('data-status', 'none');
    await expect(piles).toContainText('Sans période');
    await expect(piles.getByTestId('maintenance-row-subtitle')).toHaveCount(0);
    await expect(piles).toContainText('Jamais enregistré');
    await expect(piles).not.toContainText(/en retard|dans \d+ j|aujourd'hui/i);

    // « Ajouter une intervention »: the record shows as the last one, still no status; the toast has no « Prochaine échéance : … ».
    await piles.getByTestId('add-intervention').click();
    await page.getByTestId('record-save').click();
    const toast = page.getByTestId('toast-recorded');
    await expect(toast).toContainText('Intervention enregistrée');
    await expect(toast).not.toContainText('Prochain');
    await expect(piles).toContainText('Dernier :');
    await expect(piles).not.toContainText('Jamais enregistré');
    await expect(piles).toHaveAttribute('data-status', 'none');
    await expect(page.getByTestId('history-row')).toHaveCount(1);
  });

  test('listed after the maintenances with a due date, recorded ones first, and editable back to a period', async ({ page, request }) => {
    const { s, deviceId } = await seed(request);
    await createType(request, s, deviceId, { name: 'Test annuel', intervalMonths: 12, lastInterventionDate: monthsAgo(11) });
    await createType(request, s, deviceId, { name: 'Zéro mémoire', intervalMonths: null });
    await createType(request, s, deviceId, { name: 'Ampoule', intervalMonths: null });
    await openAs(page, s, `/fr/devices/${deviceId}`);

    // With a due date first, then « Sans période » (never recorded: by name).
    const rows = page.getByTestId('maintenance-row');
    await expect(rows).toHaveCount(3);
    await expect(rows.nth(0)).toContainText('Test annuel');
    await expect(rows.nth(1)).toContainText('Ampoule');
    await expect(rows.nth(2)).toContainText('Zéro mémoire');

    // Recorded ones come before the never recorded ones.
    await row(page, 'Zéro mémoire').getByTestId('add-intervention').click();
    await page.getByTestId('record-save').click();
    await expect(row(page, 'Zéro mémoire')).toContainText('Dernier :');
    await page.reload();
    await expect(rows).toHaveCount(3);
    await expect(rows.nth(1)).toContainText('Zéro mémoire');
    await expect(rows.nth(2)).toContainText('Ampoule');

    // Re-opened on « Sans période », and back to a period.
    await row(page, 'Ampoule').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    const modal = page.getByTestId('type-modal');
    await expect(modal.getByTestId('type-freq')).toHaveValue('none');
    await modal.getByTestId('type-freq').selectOption('12');
    // Never recorded: starts like a created type, with no intervention → no due date, so no « Prochaine échéance » line (#492; the application never guesses a date).
    await expect(modal.getByTestId('type-next-due-region')).toHaveCount(0);
    await modal.getByTestId('type-save').click();
    await expect(row(page, 'Ampoule')).not.toContainText('Sans période');
    await expect(row(page, 'Ampoule').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    await expect(row(page, 'Ampoule')).toHaveAttribute('data-status', 'none'); // a period but no intervention yet: no status
    await expect(row(page, 'Ampoule')).toContainText('À renseigner');
  });

  test('a house with only « Sans période » maintenances has no status; the home page lists nothing to handle', async ({ page, request }) => {
    const { s, houseId, deviceId } = await seed(request);
    await createType(request, s, deviceId, { name: 'Piles', intervalMonths: null });

    await openAs(page, s, `/fr/houses/${houseId}`);
    const device = page.getByTestId('device-row');
    await expect(device).toHaveCount(1);
    await expect(device).toContainText('Sans période');
    await expect(device).not.toContainText(/à jour|en retard|à faire/i);
    await expect(page.getByText(/\d+\/\d+ à jour/)).toHaveCount(0);

    // The house carries the API's aggregated state `no_period`: « Sans période » (#513, #514).
    await openAs(page, s, '/fr/houses');
    await expect(page.getByTestId('house-card-no-status')).toHaveText('Sans période');

    await openAs(page, s, '/fr/dashboard');
    await expect(page.getByTestId('maintenance-row')).toHaveCount(0);
  });
});
