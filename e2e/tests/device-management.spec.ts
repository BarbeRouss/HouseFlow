import { test, expect } from '../fixtures/auth';
import { HousePage } from '../pages/house-page';
import { createDevice, createHouse, createType, monthsAgo, openAs, registerUser } from '../fixtures/maintenance-seed';

// M2 (add a device from P09) and the P09 device list (C4 rows). The fixture lands on the empty
// P09 of « Ma maison » (owner).
test.describe('User Flow 2: Device Management', () => {
  test('Add a catalogue device: M2 → P10, then its row on the house page', async ({ authenticatedPage: page }) => {
    const houses = new HousePage(page);
    const houseUrl = page.url();

    await houses.openAddDevice();
    const modal = houses.deviceModal;
    await expect(modal.getByRole('heading', { name: /nouvel appareil/i })).toBeVisible();

    // Type required: « Ajouter » disabled until a chip is chosen; the name follows the type label.
    await expect(modal.getByTestId('device-modal-submit')).toBeDisabled();
    await modal.getByTestId('device-type-gasBoiler').click();
    await expect(modal.getByTestId('device-type-gasBoiler')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('device-name')).toHaveValue('Chaudière gaz');
    await modal.getByTestId('device-type-heatPump').click();
    await expect(modal.getByTestId('device-name')).toHaveValue('Pompe à chaleur');

    // Once edited, the name no longer follows the type.
    await modal.getByTestId('device-name').fill('Chaudière Sous-sol');
    await modal.getByTestId('device-type-gasBoiler').click();
    await expect(modal.getByTestId('device-name')).toHaveValue('Chaudière Sous-sol');

    await modal.getByTestId('device-brand').fill('Viessmann');
    await modal.getByTestId('device-model').fill('Vitodens 200');

    // Creating a device creates no maintenance: nothing to date, so M2 has no « Dernière intervention ».
    await expect(modal.getByTestId('device-last-maintenance')).toHaveCount(0);
    await expect(modal.getByTestId('device-modal-submit')).toBeEnabled();

    await modal.getByTestId('device-modal-submit').click();
    await expect(page).toHaveURL(/\/fr\/devices\/[a-f0-9-]+$/);
    await expect(page.getByRole('heading', { name: 'Chaudière Sous-sol', level: 1 })).toBeVisible();

    // No maintenance was created: P10 shows the empty state with the suggestion.
    await expect(page.getByTestId('maintenance-row')).toHaveCount(0);
    await expect(page.getByTestId('types-empty')).toBeVisible();
    await expect(page.getByTestId('maintenance-suggestion')).toBeVisible();

    // Back on P09: the row shows brand + model and no maintenance, no percentage.
    await page.goto(houseUrl);
    const row = houses.deviceRow('Chaudière Sous-sol');
    await expect(row).toBeVisible();
    await expect(row.getByTestId('device-row-subtitle')).toHaveText('Viessmann Vitodens 200');
    await expect(row).toContainText(/aucun entretien/i);
    await expect(page.getByText(/%/)).toHaveCount(0);
  });

  test('Climatisation, Alarme and Pompe hydrophore are selectable catalogue types', async ({ authenticatedPage: page }) => {
    const houses = new HousePage(page);

    await houses.openAddDevice();
    const modal = houses.deviceModal;
    await modal.getByTestId('device-type-airConditioner').click();
    await expect(modal.getByTestId('device-name')).toHaveValue('Climatisation');
    await modal.getByTestId('device-type-alarm').click();
    await expect(modal.getByTestId('device-name')).toHaveValue('Alarme');
    await modal.getByTestId('device-type-pressurePump').click();
    await expect(modal.getByTestId('device-name')).toHaveValue('Pompe hydrophore');
  });

  test('« Autre » creates a device without maintenance and without suggestion', async ({ authenticatedPage: page }) => {
    const houses = new HousePage(page);
    const houseUrl = page.url();

    await houses.openAddDevice();
    await houses.deviceModal.getByTestId('device-type-other').click();
    await expect(houses.deviceModal.getByTestId('device-name')).toHaveValue('Autre');
    await houses.deviceModal.getByTestId('device-name').fill('Pompe hydrophore');
    await houses.deviceModal.getByTestId('device-modal-submit').click();
    await expect(page).toHaveURL(/\/fr\/devices\/[a-f0-9-]+$/);
    await expect(page.getByTestId('types-empty')).toBeVisible();
    await expect(page.getByTestId('maintenance-suggestion')).toHaveCount(0);
    await expect(page.getByTestId('add-maintenance-type')).toBeVisible();

    await page.goto(houseUrl);
    await expect(houses.deviceRow('Pompe hydrophore')).toContainText(/aucun entretien/i);
  });

  test('Cancel closes M2 without creating anything', async ({ authenticatedPage: page }) => {
    const houses = new HousePage(page);

    await houses.openAddDevice();
    await houses.deviceModal.getByTestId('device-type-vmc').click();
    await houses.deviceModal.getByRole('button', { name: /annuler/i }).click();
    await expect(houses.deviceModal).toHaveCount(0);
    await expect(page.getByTestId('devices-empty')).toBeVisible();
  });

  test('Devices are sorted by status; subtitle is brand + model, else the device type', async ({ page, request }) => {
    const houses = new HousePage(page);
    const s = await registerUser(request);
    const houseId = await createHouse(request, s, 'Maison des Lilas');
    // Up to date: serviced this month → next due in about a year.
    const boiler = await createDevice(request, s, houseId, { name: 'Chaudière', type: 'Chaudière Gaz' });
    await createType(request, s, boiler, { name: 'Entretien annuel', lastInterventionDate: monthsAgo(0) });
    // Due: last done 11 months ago, yearly → due next month, inside the 10 % window (À faire).
    const detector = await createDevice(request, s, houseId, { name: 'Détecteur', type: 'Détecteur de Fumée' });
    await createType(request, s, detector, { name: 'Test', lastInterventionDate: monthsAgo(11) });
    // Overdue: swept two years ago, yearly.
    const stove = await createDevice(request, s, houseId, { name: 'Poêle', type: 'Poêle à Bois' });
    await createType(request, s, stove, { name: 'Ramonage', lastInterventionDate: monthsAgo(24) });
    await openAs(page, s, `/fr/houses/${houseId}`);

    const rows = houses.deviceRows();
    await expect(rows).toHaveCount(3);
    await expect(rows.nth(0)).toHaveAttribute('data-status', 'overdue');
    await expect(rows.nth(0).getByTestId('device-row-subtitle')).toHaveText('Poêle à bois');
    await expect(rows.nth(0)).toContainText('En retard');
    await expect(rows.nth(1)).toHaveAttribute('data-status', 'pending');
    await expect(rows.nth(1).getByTestId('device-row-subtitle')).toHaveText('Détecteur de fumée');
    await expect(rows.nth(1)).toContainText('À faire');
    await expect(rows.nth(2)).toHaveAttribute('data-status', 'up_to_date');
    await expect(rows.nth(2).getByTestId('device-row-subtitle')).toHaveText('Chaudière gaz');

    // The house ring counts « à jour » maintenances: 1 out of 3.
    await expect(page.getByTestId('progress-ring')).toContainText('1/3');

    // A row is a link to P10.
    await houses.deviceRow('Poêle').click({ position: { x: 5, y: 5 } });
    await expect(page).toHaveURL(/\/fr\/devices\/[a-f0-9-]+$/);
  });
});
