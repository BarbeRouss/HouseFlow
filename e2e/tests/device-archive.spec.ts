import { test, expect, Page } from '@playwright/test';
import { createInvitationViaApi, registerViaApi } from '../fixtures/auth';
import {
  API_URL, createDevice, createHouse, createType, isoDaysAgo, monthsAgo, openAs, registerUser, Session,
} from '../fixtures/maintenance-seed';

/**
 * #598 « Archiver un appareil » : a decommissioned device keeps its history but leaves the lists, the statuses, the score and the
 * home page; its page is read-only; « Réactiver » brings it back with its due dates. Data is seeded through the API; the
 * browser drives the archive, the lists and the device page.
 */

const row = (page: Page, name: string) => page.getByTestId('maintenance-row').filter({ hasText: name });

async function archiveViaApi(request: Parameters<typeof registerUser>[0], s: Session, deviceId: string) {
  const res = await request.post(`${API_URL}/api/v1/devices/${deviceId}/archive`, { headers: { Authorization: `Bearer ${s.token}` } });
  expect(res.ok(), `archive: HTTP ${res.status()}`).toBeTruthy();
}

/** A house with a boiler late on its annual service and a VMC up to date. */
async function seedLateAndFine(request: Parameters<typeof registerUser>[0]) {
  const s = await registerUser(request);
  const houseId = await createHouse(request, s);
  const late = await createDevice(request, s, houseId, { name: 'Vieille chaudière', type: 'Chaudière Gaz' });
  await createType(request, s, late, { name: 'Entretien annuel', intervalMonths: 12, lastInterventionDate: monthsAgo(14) });
  const fine = await createDevice(request, s, houseId, { name: 'VMC salon', type: 'VMC' });
  await createType(request, s, fine, { name: 'Nettoyage', intervalMonths: 12, lastInterventionDate: isoDaysAgo(5) });
  return { s, houseId, late, fine };
}

test.describe('Archiver un appareil (#598)', () => {
  test('Archiver depuis la fiche : l\'appareil disparaît de la maison, du tableau de bord et du score, reste consultable', async ({ page, request }) => {
    const { s, houseId, late } = await seedLateAndFine(request);

    // Before: the late device makes the house and the home page overdue.
    await openAs(page, s, '/fr/dashboard');
    await expect(page.getByTestId('dashboard-tasks').getByTestId('maintenance-row')).toHaveCount(1);
    await openAs(page, s, `/fr/houses/${houseId}`);
    await expect(page.getByTestId('device-row')).toHaveCount(2);
    await expect(page.getByTestId('archived-devices')).toHaveCount(0);

    // « Archiver l'appareil » opens a short, non-destructive confirmation; « Annuler » changes nothing.
    await openAs(page, s, `/fr/devices/${late}`);
    await page.getByTestId('device-menu').click();
    await page.getByTestId('device-archive').click();
    const dialog = page.getByTestId('device-archive-dialog');
    await expect(dialog).toContainText("L'appareil et son historique sont conservés");
    await expect(dialog).toContainText('Vous pourrez le réactiver');
    await dialog.getByRole('button', { name: 'Annuler' }).click();
    await expect(dialog).toBeHidden();
    await expect(page.getByTestId('device-archived-banner')).toHaveCount(0);

    await page.getByTestId('device-menu').click();
    await page.getByTestId('device-archive').click();
    await dialog.getByTestId('confirm-action').click();
    await expect(dialog).toBeHidden();
    await expect(page.getByTestId('toast-archived')).toContainText('Vieille chaudière archivé');

    // The page: a banner with the date and « Réactiver »; read-only; the rows have no state, only the last intervention.
    const banner = page.getByTestId('device-archived-banner');
    await expect(banner).toContainText(/Archivé le /);
    await expect(banner.getByTestId('device-unarchive')).toBeVisible();
    const r = row(page, 'Entretien annuel');
    await expect(r).toHaveAttribute('data-status', 'none');
    await expect(r).toContainText('Dernière intervention');
    await expect(r).not.toContainText(/en retard|à faire|à jour|Aucun entretien/i);
    await expect(page.getByTestId('add-intervention')).toHaveCount(0);
    await expect(page.getByTestId('maintenance-row-menu')).toHaveCount(0);
    await expect(page.getByTestId('add-maintenance-type')).toHaveCount(0);
    await expect(page.getByTestId('history-row').first()).toBeVisible(); // the history is kept…
    await page.getByTestId('device-menu').click();
    await expect(page.getByTestId('device-edit')).toHaveCount(0); // …but nothing can be changed
    await expect(page.getByTestId('device-archive')).toHaveCount(0);
    await expect(page.getByTestId('device-delete')).toBeVisible(); // « Supprimer » stays
    await page.keyboard.press('Escape');

    // The house: only the fine device is listed and counted; the archived one is in the collapsed section.
    await openAs(page, s, `/fr/houses/${houseId}`);
    await expect(page.getByTestId('devices-list').getByTestId('device-row')).toHaveCount(1);
    await expect(page.getByTestId('devices-list')).not.toContainText('Vieille chaudière');
    await expect(page.getByTestId('house-summary').getByTestId('progress-ring')).toBeVisible();
    await expect(page.getByTestId('house-banner').locator('.hf-chip')).toHaveCount(1);
    const archived = page.getByTestId('archived-devices');
    await expect(archived.getByTestId('archived-devices-toggle')).toContainText('Appareils archivés (1)');
    await expect(archived.getByTestId('device-row')).toBeHidden(); // collapsed
    await archived.getByTestId('archived-devices-toggle').click();
    const archivedRow = archived.getByTestId('device-row');
    await expect(archivedRow).toContainText('Vieille chaudière');
    await expect(archivedRow.getByTestId('device-row-archived')).toContainText('Archivé le');
    await expect(archivedRow).not.toContainText(/en retard|à jour|Aucun entretien/i);

    // The home page and the houses list: nothing late any more.
    await openAs(page, s, '/fr/dashboard');
    await expect(page.getByTestId('dashboard-greeting')).toBeVisible();
    await expect(page.getByTestId('dashboard-tasks')).toHaveCount(0);
    await openAs(page, s, '/fr/houses');
    await expect(page.getByTestId('house-card')).toHaveAttribute('data-status', 'up_to_date');

    // The archived page is still reachable from the house.
    await openAs(page, s, `/fr/houses/${houseId}`);
    await page.getByTestId('archived-devices-toggle').click();
    await page.getByTestId('archived-devices').getByTestId('device-row-link').click();
    await expect(page.getByRole('heading', { level: 1, name: 'Vieille chaudière' })).toBeVisible();
    await expect(page.getByTestId('device-archived-banner')).toBeVisible();
  });

  test('Réactiver : l\'appareil revient avec ses échéances, un entretien en retard l\'est toujours', async ({ page, request }) => {
    const { s, houseId, late } = await seedLateAndFine(request);
    await archiveViaApi(request, s, late);

    await openAs(page, s, `/fr/devices/${late}`);
    await expect(page.getByTestId('device-archived-banner')).toBeVisible();
    await page.getByTestId('device-unarchive').click();
    await expect(page.getByTestId('toast-unarchived')).toContainText('Vieille chaudière réactivé');
    await expect(page.getByTestId('device-archived-banner')).toHaveCount(0);
    const r = row(page, 'Entretien annuel');
    await expect(r).toHaveAttribute('data-status', 'overdue');
    await expect(r).toContainText(/en retard/i);
    await expect(r.getByTestId('add-intervention')).toBeVisible();

    await openAs(page, s, `/fr/houses/${houseId}`);
    await expect(page.getByTestId('devices-list').getByTestId('device-row')).toHaveCount(2);
    await expect(page.getByTestId('archived-devices')).toHaveCount(0);
    await openAs(page, s, '/fr/dashboard');
    await expect(page.getByTestId('dashboard-tasks').getByTestId('maintenance-row')).toHaveCount(1);
  });

  test('Le seul appareil d\'une maison archivé : la maison n\'a plus d\'état, la section archivée reste visible', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s);
    const deviceId = await createDevice(request, s, houseId, { name: 'Poêle', type: 'Poêle à bois' });
    await createType(request, s, deviceId, { name: 'Ramonage', intervalMonths: 12, lastInterventionDate: monthsAgo(14) });
    await archiveViaApi(request, s, deviceId);

    await openAs(page, s, `/fr/houses/${houseId}`);
    await expect(page.getByTestId('devices-empty')).toBeVisible();
    await expect(page.getByTestId('archived-devices-toggle')).toContainText('Appareils archivés (1)');
    await openAs(page, s, '/fr/houses');
    await expect(page.getByTestId('house-card')).toHaveAttribute('data-status', 'none');
  });

  test('Un lecteur voit l\'appareil archivé, sans bouton pour le réactiver ni le modifier', async ({ page, request }) => {
    const { s, houseId, late } = await seedLateAndFine(request);
    await archiveViaApi(request, s, late);
    const invitation = await createInvitationViaApi(request, s.token, houseId, 'CollaboratorRO', `ro-${Date.now()}@houseflow.test`);
    const reader = await registerViaApi(request, { firstName: 'Lecteur', lastName: 'Seul', email: invitation.email }, invitation.token);

    await openAs(page, { token: reader.token, refreshCookie: reader.refreshCookie, userId: reader.userId }, `/fr/devices/${late}`);
    await expect(page.getByTestId('device-archived-banner')).toContainText('Archivé le');
    await expect(page.getByTestId('device-unarchive')).toHaveCount(0);
    await expect(page.getByTestId('device-menu')).toHaveCount(0);
    await expect(page.getByTestId('add-intervention')).toHaveCount(0);
  });

  test('Écriture sur un appareil archivé dans un autre onglet : message clair, rien n\'est modifié', async ({ page, request }) => {
    const { s, late } = await seedLateAndFine(request);
    await openAs(page, s, `/fr/devices/${late}`);
    await expect(row(page, 'Entretien annuel').getByTestId('add-intervention')).toBeVisible();

    // Archived elsewhere (another tab, another member) while this page is still open.
    await archiveViaApi(request, s, late);

    await row(page, 'Entretien annuel').getByTestId('add-intervention').click();
    await page.getByTestId('record-save').click();
    await expect(page.getByTestId('record-modal')).toContainText('Cet appareil est archivé');
  });
});
