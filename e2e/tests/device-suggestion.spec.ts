import { test, expect, createInvitationViaApi, registerViaApi } from '../fixtures/auth';
import { HousePage } from '../pages/house-page';
import { createDevice, createHouse, createType, monthsAgo, openAs, registerUser } from '../fixtures/maintenance-seed';

// #461 · creating a device creates no maintenance: P10 (no maintenance yet) suggests the catalogue's usual
// one, « Ajouter » opens M4 pre-filled, and nothing exists before M4 is saved.
test.describe('Suggested maintenance on the device page (P10)', () => {
  test('Create a device → no maintenance → suggestion → M4 pre-filled → saved, suggestion gone', async ({ authenticatedPage: page }) => {
    const houses = new HousePage(page);
    await houses.addDevice({ type: 'gasBoiler', name: 'Chaudière gaz' });

    // No maintenance was created with the device.
    await expect(page.getByTestId('maintenance-row')).toHaveCount(0);
    const suggestion = page.getByTestId('maintenance-suggestion');
    await expect(suggestion).toBeVisible();
    await expect(suggestion.getByTestId('suggestion-name')).toHaveText('Entretien annuel');
    await expect(suggestion.getByTestId('suggestion-frequency')).toHaveText('tous les ans');
    // The usual « Ajouter un entretien » stays next to it.
    await expect(page.getByTestId('types-empty').getByTestId('add-maintenance-type')).toBeVisible();

    // « Ajouter » opens M4 pre-filled (name, frequency, « Après la dernière fois »).
    await suggestion.getByTestId('suggestion-add').click();
    const modal = page.getByTestId('type-modal');
    await expect(modal).toBeVisible();
    await expect(modal.getByTestId('type-name')).toHaveValue('Entretien annuel');
    await expect(modal.getByTestId('type-freq-12')).toHaveAttribute('aria-checked', 'true');
    await expect(modal.getByTestId('type-schedule-summary')).toContainText('Après la dernière intervention'); // folded line

    // Cancelling creates nothing: the suggestion is still there after a reload.
    await modal.getByRole('button', { name: /annuler/i }).click();
    await expect(modal).toHaveCount(0);
    await page.reload();
    await expect(page.getByTestId('maintenance-row')).toHaveCount(0);
    await expect(page.getByTestId('maintenance-suggestion')).toBeVisible();

    // Saving creates the maintenance and the suggestion goes away.
    await page.getByTestId('suggestion-add').click();
    await expect(page.getByTestId('type-name')).toHaveValue('Entretien annuel');
    await page.getByTestId('type-save').click();
    await expect(page.getByTestId('type-modal')).toHaveCount(0);
    await expect(page.getByTestId('maintenance-row')).toHaveCount(1);
    await expect(page.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    await expect(page.getByTestId('maintenance-suggestion')).toHaveCount(0);
    await expect(page.getByTestId('types-empty')).toHaveCount(0);
  });

  test('The suggestion follows the catalogue: 6 months for a VMC, 2 years for a heat pump', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s);
    const vmc = await createDevice(request, s, houseId, { name: 'VMC', type: 'VMC' });
    const heatPump = await createDevice(request, s, houseId, { name: 'PAC', type: 'Pompe à Chaleur' });

    await openAs(page, s, `/fr/devices/${vmc}`);
    await expect(page.getByTestId('suggestion-name')).toHaveText('Nettoyage des bouches');
    await expect(page.getByTestId('suggestion-frequency')).toHaveText('tous les 6 mois');
    await page.getByTestId('suggestion-add').click();
    await expect(page.getByTestId('type-name')).toHaveValue('Nettoyage des bouches');
    await expect(page.getByTestId('type-freq-6')).toHaveAttribute('aria-checked', 'true');

    await page.goto(`/fr/devices/${heatPump}`);
    await expect(page.getByTestId('suggestion-frequency')).toHaveText('tous les 2 ans');
    await page.getByTestId('suggestion-add').click();
    await expect(page.getByTestId('type-name')).toHaveValue('Entretien');
    await expect(page.getByTestId('type-freq-24')).toHaveAttribute('aria-checked', 'true');
  });

  test('The normal « Ajouter un entretien » stays blank after a suggestion was opened', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s);
    const deviceId = await createDevice(request, s, houseId, { name: 'Poêle', type: 'Poêle à Bois' });
    await openAs(page, s, `/fr/devices/${deviceId}`);

    await page.getByTestId('suggestion-add').click();
    await expect(page.getByTestId('type-name')).toHaveValue('Ramonage');
    await page.getByTestId('type-modal').getByRole('button', { name: /annuler/i }).click();
    await page.getByTestId('add-maintenance-type').click();
    await expect(page.getByTestId('type-name')).toHaveValue('');
    await expect(page.getByTestId('type-freq-12')).toHaveAttribute('aria-checked', 'true');
  });

  test('No suggestion for « Autre », once a maintenance exists, or for a read-only member', async ({ page, request }) => {
    const owner = await registerUser(request, 'Owner', 'Lilas');
    const houseId = await createHouse(request, owner);
    const other = await createDevice(request, owner, houseId, { name: 'Appareil libre', type: 'Autre' });
    const serviced = await createDevice(request, owner, houseId, { name: 'Chaudière', type: 'Chaudière Gaz' });
    await createType(request, owner, serviced, { name: 'Entretien annuel', lastIntervention: monthsAgo(3) });
    const empty = await createDevice(request, owner, houseId, { name: 'Détecteur', type: 'Détecteur de Fumée' });

    await openAs(page, owner, `/fr/devices/${other}`);
    await expect(page.getByTestId('types-empty')).toBeVisible();
    await expect(page.getByTestId('maintenance-suggestion')).toHaveCount(0);

    await page.goto(`/fr/devices/${serviced}`);
    await expect(page.getByTestId('maintenance-row')).toHaveCount(1);
    await expect(page.getByTestId('maintenance-suggestion')).toHaveCount(0);

    // Same device without maintenance: the owner gets the suggestion, a reader does not (R5).
    await page.goto(`/fr/devices/${empty}`);
    await expect(page.getByTestId('maintenance-suggestion')).toBeVisible();

    const invitation = await createInvitationViaApi(request, owner.token, houseId, 'CollaboratorRO');
    const ro = await registerViaApi(request, { firstName: 'Read', lastName: 'Only', email: invitation.email }, invitation.token);
    // The owner's rotated refresh cookie (set by the API, with its own path) would shadow the reader's: start clean.
    await page.context().clearCookies();
    await openAs(page, { token: ro.token, refreshCookie: ro.refreshCookie, userId: ro.userId }, `/fr/devices/${empty}`);
    await expect(page.getByTestId('types-empty')).toBeVisible();
    await expect(page.getByTestId('maintenance-suggestion')).toHaveCount(0);
    await expect(page.getByTestId('add-maintenance-type')).toHaveCount(0);
  });
});
