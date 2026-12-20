import { test, expect } from '@playwright/test';
import { createDevice, createHouse, createType, listMaintenances, monthsAgo, openAs, registerUser } from '../fixtures/maintenance-seed';

/**
 * #514 · the front end shows what the API sends — the state (status), the order of the lists and the number of days
 * (`daysUntilDue`) — and decides none of them (ADR-004). Same screens and labels as before, in the API's order.
 */

const todayUtc = () => new Date().toISOString().split('T')[0];

test.describe('The Web shows the states, the order and the days of the API (#514)', () => {
  test('houses (P07, P08) and devices (P09): one label per API state, listed in the order received', async ({ page, request }) => {
    const s = await registerUser(request);
    // Created in the reverse of the expected order: overdue, to_fill, no_period, none (the API sorts them, then by name).
    const empty = await createHouse(request, s, 'A Maison vide');
    const noPeriod = await createHouse(request, s, 'B Maison sans période');
    const toFill = await createHouse(request, s, 'C Maison à renseigner');
    const late = await createHouse(request, s, 'D Maison en retard');

    const piles = await createDevice(request, s, noPeriod, { name: 'Détecteur' });
    await createType(request, s, piles, { name: 'Piles', intervalMonths: null });
    const filter = await createDevice(request, s, toFill, { name: 'Adoucisseur' });
    await createType(request, s, filter, { name: 'Sel' });
    const stove = await createDevice(request, s, late, { name: 'Poêle', type: 'Poêle à Bois' });
    await createType(request, s, stove, { name: 'Ramonage', lastInterventionDate: monthsAgo(24) });
    await createDevice(request, s, empty, { name: 'Prise' });

    const expected = [
      ['D Maison en retard', 'En retard'],
      ['C Maison à renseigner', 'À renseigner'],
      ['B Maison sans période', 'Sans période'],
      ['A Maison vide', 'Aucun entretien'],
    ];
    for (const path of ['/fr/houses', '/fr/dashboard']) {
      await openAs(page, s, path);
      const cards = page.getByTestId('house-card');
      await expect(cards).toHaveCount(4);
      for (const [i, [name, label]] of expected.entries()) {
        await expect(cards.nth(i).getByTestId('house-card-link')).toHaveText(name);
        await expect(cards.nth(i)).toContainText(label);
      }
    }

    // P09: the devices of one house in the API's order (overdue, to_fill, no_period, none).
    const mixed = await createHouse(request, s, 'E Maison mixte');
    await createDevice(request, s, mixed, { name: 'Z Rien' });
    const d2 = await createDevice(request, s, mixed, { name: 'Y Sans période' });
    await createType(request, s, d2, { name: 'Piles', intervalMonths: null });
    const d3 = await createDevice(request, s, mixed, { name: 'X À renseigner' });
    await createType(request, s, d3, { name: 'Sel' });
    const d4 = await createDevice(request, s, mixed, { name: 'W Poêle', type: 'Poêle à Bois' });
    await createType(request, s, d4, { name: 'Ramonage', lastInterventionDate: monthsAgo(24) });

    await openAs(page, s, `/fr/houses/${mixed}`);
    const rows = page.getByTestId('device-row');
    await expect(rows).toHaveCount(4);
    const order = [
      ['W Poêle', 'En retard'],
      ['X À renseigner', 'À renseigner'],
      ['Y Sans période', 'Sans période'],
      ['Z Rien', 'Aucun entretien'],
    ];
    for (const [i, [name, label]] of order.entries()) {
      await expect(rows.nth(i).getByTestId('device-row-link')).toHaveText(name);
      await expect(rows.nth(i)).toContainText(label);
    }
  });

  test('the days shown come from daysUntilDue: today (0) and late (negative), on the dashboard and on the device', async ({ page, request }) => {
    const s = await registerUser(request);
    const houseId = await createHouse(request, s);
    const deviceId = await createDevice(request, s, houseId, { name: 'Chaudière', type: 'Chaudière Gaz' });
    const today = todayUtc();
    // Monthly on today's day of the month: the grid starts today (0 day). Yearly done two years ago: late.
    await createType(request, s, deviceId, {
      name: 'Relevé compteur', intervalMonths: 1, scheduleMode: 'FixedDate', anchorDay: Number(today.slice(8, 10)),
    });
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastInterventionDate: monthsAgo(24) });

    const types = await listMaintenances(request, s, deviceId);
    const todayType = types.find(t => t.name === 'Relevé compteur')!;
    const lateType = types.find(t => t.name === 'Entretien annuel')!;
    expect(todayType.daysUntilDue).toBe(0);
    expect(lateType.daysUntilDue).toBeLessThan(0);
    const lateText = `En retard de ${-lateType.daysUntilDue!} j`;

    for (const path of ['/fr/dashboard', `/fr/devices/${deviceId}`]) {
      await openAs(page, s, path);
      const rows = page.getByTestId('maintenance-row');
      await expect(rows).toHaveCount(2);
      // The API's order: the late one first, then the one due today.
      await expect(rows.nth(0)).toContainText('Entretien annuel');
      await expect(rows.nth(0)).toContainText(lateText);
      await expect(rows.nth(1)).toContainText('Relevé compteur');
      await expect(rows.nth(1)).toContainText("Aujourd'hui");
    }
  });
});
