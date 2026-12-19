import { test, expect } from '@playwright/test';
import { createDevice, createHouse, createType, localToday, monthsAgo, openAs, registerUser } from '../fixtures/maintenance-seed';

/** P07 · Accueil: header counters (R3), grouped C3 rows, « Mes maisons », empty / all-up-to-date states. */
test.describe('Home (P07)', () => {
  test('No house → only the « Commencer » block, to P05', async ({ page, request }) => {
    const s = await registerUser(request);
    await openAs(page, s, '/fr/dashboard');

    const empty = page.getByTestId('dashboard-empty');
    await expect(empty.getByRole('heading', { name: 'Ajoutez votre maison' })).toBeVisible();
    await expect(empty).toContainText('Choisissez vos équipements, on calcule les échéances.');
    await expect(page.getByTestId('dashboard-start')).toHaveAttribute('href', '/fr/setup/house');
    await expect(page.getByTestId('dashboard-tasks')).toHaveCount(0);
  });

  test('Tasks to handle grouped « En retard » then « À faire prochainement », header counters', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s, 'Maison des Lilas');
    const stove = await createDevice(request, s, houseId, { name: 'Poêle à bois', type: 'Poêle à Bois' });
    const boiler = await createDevice(request, s, houseId, { name: 'Chaudière gaz', type: 'Chaudière Gaz' });
    await createType(request, s, stove, { name: 'Ramonage', lastInterventionDate: monthsAgo(24) }); // overdue
    await createType(request, s, boiler, { name: 'Entretien annuel', lastInterventionDate: monthsAgo(11) }); // due next month (inside the 10 % window)
    await createType(request, s, boiler, { name: 'Contrôle pression', intervalMonths: 6, lastInterventionDate: monthsAgo(1) }); // up to date
    await openAs(page, s, '/fr/dashboard');

    await expect(page.getByTestId('dashboard-greeting')).toHaveText('Bonjour Maint');
    await expect(page.getByTestId('dashboard-title')).toHaveText('2 entretiens à traiter');
    await expect(page.getByTestId('dashboard-subtitle')).toHaveText('dont 1 en retard');
    await expect(page.getByTestId('progress-ring')).toHaveAttribute('aria-label', '1/3 à jour');

    const overdue = page.getByTestId('group-overdue');
    await expect(overdue.getByText('En retard', { exact: true })).toBeVisible();
    await expect(overdue.getByTestId('maintenance-row')).toHaveCount(1);
    await expect(overdue.getByTestId('maintenance-row-subtitle')).toHaveText('Poêle à bois · Maison des Lilas');
    const due = page.getByTestId('group-due');
    await expect(due.getByText('À faire prochainement')).toBeVisible();
    await expect(due.getByTestId('maintenance-row')).toHaveCount(1);
    await expect(page.getByText('Contrôle pression')).toHaveCount(0);

    // P07 has no ⋯ menu (#489): « Ajouter une intervention » on every row, nothing else.
    await expect(page.getByTestId('maintenance-row-menu')).toHaveCount(0);
    await expect(overdue.getByTestId('add-intervention')).toHaveText('Ajouter une intervention', { useInnerText: true });
    await expect(overdue.getByTestId('add-intervention')).toHaveClass(/hf-btn-primary/); // filled when overdue
    await expect(due.getByTestId('add-intervention')).toHaveClass(/hf-btn-outline/);

    // « Mes maisons »: C4 cards + « Tout voir » → P08; score card « sur 1 maison ».
    await expect(page.getByTestId('dashboard-houses').getByTestId('house-card')).toHaveCount(1);
    await expect(page.getByTestId('dashboard-houses-all')).toHaveAttribute('href', '/fr/houses');
    await expect(page.getByTestId('dashboard-score-houses')).toHaveText('sur 1 maison');
  });

  test('« Ajouter une intervention » (M3) removes the row and updates the counters and the nav badge', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s);
    const stove = await createDevice(request, s, houseId, { name: 'Poêle à bois', type: 'Poêle à Bois' });
    await createType(request, s, stove, { name: 'Ramonage', lastInterventionDate: monthsAgo(24) });
    await createType(request, s, stove, { name: 'Nettoyage vitre', lastInterventionDate: monthsAgo(11) });
    await openAs(page, s, '/fr/dashboard');

    await expect(page.getByTestId('dashboard-title')).toContainText('2 entretiens à traiter');
    const badge = page.locator('[data-testid="nav-badge"]:visible').first();
    await expect(badge).toHaveText(/^2/);
    const row = page.getByTestId('maintenance-row').filter({ hasText: 'Ramonage' });
    await row.getByTestId('add-intervention').click();
    await expect(page.getByTestId('record-date')).toHaveValue(localToday());
    await page.getByTestId('record-save').click();

    await expect(page.getByTestId('toast-recorded')).toContainText('Intervention enregistrée');
    await expect(page.getByTestId('toast-recorded')).toContainText('Prochaine échéance :');
    await expect(row).toHaveCount(0);
    await expect(page.getByTestId('dashboard-title')).toContainText('1 entretien à traiter');
    await expect(page.getByTestId('dashboard-subtitle')).toHaveCount(0);
    await expect(page.getByTestId('progress-ring')).toHaveAttribute('aria-label', '1/2 à jour');
    await expect(badge).toHaveText(/^1/);
  });

  test('Everything up to date → « Tout est à jour · Prochain : … »', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s);
    const boiler = await createDevice(request, s, houseId, { name: 'Chaudière gaz', type: 'Chaudière Gaz' });
    await createType(request, s, boiler, { name: 'Contrôle pression', lastInterventionDate: monthsAgo(2) });
    await openAs(page, s, '/fr/dashboard');

    await expect(page.getByTestId('dashboard-title')).toHaveText('Tout est à jour');
    await expect(page.getByTestId('dashboard-subtitle')).toContainText('Prochain : Contrôle pression · ');
    await expect(page.getByTestId('progress-ring')).toHaveAttribute('aria-label', '1/1 à jour');
    await expect(page.getByTestId('dashboard-tasks')).toHaveCount(0);
  });

  test('« À renseigner (n) »: a period without any intervention is listed apart, outside the counters; « Ajouter une intervention » moves it out', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s, 'Maison des Lilas');
    const boiler = await createDevice(request, s, houseId, { name: 'Chaudière gaz', type: 'Chaudière Gaz' });
    await createType(request, s, boiler, { name: 'Entretien annuel' }); // a period, no intervention: « À renseigner »
    await createType(request, s, boiler, { name: 'Piles', intervalMonths: null }); // « Sans période »: never listed
    await createType(request, s, boiler, { name: 'Contrôle pression', lastInterventionDate: monthsAgo(2) }); // up to date
    await openAs(page, s, '/fr/dashboard');

    const section = page.getByTestId('dashboard-to-fill');
    await expect(section.getByRole('heading', { name: 'À renseigner (1)' })).toBeVisible();
    await expect(section.getByTestId('maintenance-row')).toHaveCount(1);
    await expect(section.getByTestId('maintenance-row')).toContainText('Entretien annuel');
    await expect(section.getByTestId('maintenance-row-subtitle')).toHaveText('Chaudière gaz · Maison des Lilas');
    await expect(section).not.toContainText('Piles');
    // Counters ignore it: nothing to handle, 1 of the 2 types with a due date.
    await expect(page.getByTestId('dashboard-title')).toHaveText('Tout est à jour');
    await expect(page.getByTestId('progress-ring')).toHaveAttribute('aria-label', '1/1 à jour');
    await expect(page.locator('[data-testid="nav-badge"]:visible')).toHaveCount(0);

    await section.getByTestId('add-intervention').click();
    await page.getByTestId('record-save').click();
    await expect(page.getByTestId('toast-recorded')).toContainText('Prochaine échéance :');
    await expect(page.getByTestId('dashboard-to-fill')).toHaveCount(0);
    await expect(page.getByTestId('progress-ring')).toHaveAttribute('aria-label', '2/2 à jour');
  });

  test('Row click opens the device page (P10)', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s);
    const stove = await createDevice(request, s, houseId, { name: 'Poêle à bois', type: 'Poêle à Bois' });
    await createType(request, s, stove, { name: 'Ramonage', lastInterventionDate: monthsAgo(24) });
    await openAs(page, s, '/fr/dashboard');

    await page.getByTestId('maintenance-row').filter({ hasText: 'Ramonage' }).getByTestId('maintenance-row-subtitle').click();
    await expect(page).toHaveURL(new RegExp(`/fr/devices/${stove}$`));
  });

  test('320 px: the button is the bare plus (44 × 44), the status and the name stay readable (#489)', async ({ page, request }) => {
    await page.setViewportSize({ width: 320, height: 640 });
    const s = await registerUser(request);
    const houseId = await createHouse(request, s);
    const stove = await createDevice(request, s, houseId, { name: 'Grosse chaudière à granulés', type: 'Poêle à Bois' });
    await createType(request, s, stove, { name: 'Ramonage du conduit', lastInterventionDate: monthsAgo(26) });
    await openAs(page, s, '/fr/dashboard');

    const row = page.getByTestId('maintenance-row').filter({ hasText: 'Ramonage du conduit' });
    const add = row.getByTestId('add-intervention');
    await expect(add).toBeVisible();
    await expect(add).toHaveAccessibleName(/Ajouter une intervention — Ramonage du conduit/);
    const box = (await add.boundingBox())!;
    expect(box.width).toBeGreaterThanOrEqual(43.5);
    expect(box.width).toBeLessThanOrEqual(48);
    expect(box.height).toBeGreaterThanOrEqual(43.5);
    await expect(add).toHaveText('', { useInnerText: true });

    // The status (« En retard de … j ») is whole and does not overlap the button.
    const status = row.locator('span[data-status]:visible');
    await expect(status).toHaveCount(1);
    await expect(status).toContainText(/En retard de/);
    const clipped = await status.evaluate(e => e.scrollWidth > e.clientWidth + 1);
    expect(clipped).toBe(false);
    const sb = (await status.boundingBox())!;
    expect(sb.x + sb.width).toBeLessThanOrEqual(box.x + 0.5);

    // The name is not reduced to a few letters.
    const name = row.getByTestId('maintenance-row-name');
    const nb = (await name.boundingBox())!;
    expect(nb.width).toBeGreaterThan(120);
    expect(nb.x + nb.width).toBeLessThanOrEqual(box.x + 0.5);

    await add.click();
    await expect(page.getByTestId('record-save')).toBeEnabled();
  });
});
