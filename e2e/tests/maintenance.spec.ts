import { test, expect, Page } from '@playwright/test';
import {
  API_URL, createDevice, createHouse, createType, isoDaysAgo, isoDaysAhead, localToday, logRecord, monthsAgo, openAs, registerUser, Session,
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
  test('« Ajouter une intervention » opens M3 prefilled with today; « Enregistrer » records it: row up to date, history line, toast', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    // Last done two years ago, yearly → overdue.
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastInterventionDate: monthsAgo(24) });
    await openDevice(page, s, deviceId);

    const r = row(page, 'Entretien annuel');
    await expect(r).toHaveAttribute('data-status', 'overdue');
    await expect(r).toContainText(/En retard de \d+ j/);
    await expect(r.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    const add = r.getByTestId('add-intervention');
    await expect(add).toHaveText('Ajouter une intervention', { useInnerText: true });
    await expect(add).toHaveClass(/hf-btn-primary/); // filled when overdue
    // The month-precision « Dernière intervention » is itself a record (1st of that month).
    await expect(page.getByTestId('history-row')).toHaveCount(1);

    // The tap alone records nothing: it opens M3 in creation mode, dated today.
    let posts = 0;
    page.on('request', q => { if (q.method() === 'POST' && q.url().includes('/interventions')) posts++; });
    await add.click();
    const modal = page.getByTestId('record-modal');
    await expect(modal.getByRole('heading', { name: 'Entretien annuel', exact: true })).toBeVisible();
    await expect(modal.getByTestId('record-delete')).toHaveCount(0); // create mode
    await expect(modal.getByTestId('record-date')).toHaveValue(localToday());
    await expect(modal.getByTestId('record-save')).toBeEnabled();
    expect(posts).toBe(0);
    await expect(page.getByTestId('history-row')).toHaveCount(1);

    const post = page.waitForResponse(q => q.url().includes('/interventions') && q.request().method() === 'POST');
    await modal.getByTestId('record-save').click();
    const res = await post;
    expect(res.status()).toBe(201);
    expect(res.request().postDataJSON()).toMatchObject({ date: localToday() });

    await expect(modal).toBeHidden();
    const toast = page.getByTestId('toast-recorded');
    await expect(toast).toContainText('Intervention enregistrée');
    await expect(toast).toContainText(/Prochaine échéance : \p{L}+ \d{4}/u); // « Prochaine échéance : septembre 2027 »
    await expect(toast.getByRole('button')).toHaveCount(0); // no « Annuler », no « Ajouter des détails »: M3 was the confirmation
    await expect(r).toHaveAttribute('data-status', 'ok');
    await expect(r.getByTestId('add-intervention')).toHaveClass(/hf-btn-outline/);
    await expect(page.getByTestId('history-row')).toHaveCount(2); // newest first
  });

  test('M3 « Annuler » creates nothing', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastInterventionDate: monthsAgo(24) });
    await openDevice(page, s, deviceId);

    let posts = 0;
    page.on('request', q => { if (q.method() === 'POST' && q.url().includes('/interventions')) posts++; });
    const before = await page.getByTestId('history-row').count();
    await row(page, 'Entretien annuel').getByTestId('add-intervention').click();
    const modal = page.getByTestId('record-modal');
    await modal.getByRole('button', { name: 'Annuler' }).click();
    await expect(modal).toBeHidden();
    expect(posts).toBe(0);
    await expect(page.getByTestId('history-row')).toHaveCount(before);
    await expect(row(page, 'Entretien annuel')).toHaveAttribute('data-status', 'overdue');
    await expect(page.getByTestId('toast-recorded')).toHaveCount(0);
    // Keyboard: the focus goes back to the button that opened M3.
    await expect(row(page, 'Entretien annuel').getByTestId('add-intervention')).toBeFocused();
  });

  test('A failing save keeps M3 open with a message; the retry records the intervention', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastInterventionDate: monthsAgo(24) });
    await openDevice(page, s, deviceId);

    let fail = true;
    await page.route(/\/maintenances\/[^/]+\/interventions(\?.*)?$/, async route => {
      if (fail && route.request().method() === 'POST') {
        fail = false;
        await route.fulfill({ status: 500, contentType: 'application/json', body: '{}' });
      } else {
        await route.continue();
      }
    });
    await row(page, 'Entretien annuel').getByTestId('add-intervention').click();
    const modal = page.getByTestId('record-modal');
    await modal.getByTestId('record-save').click();
    await expect(modal.getByTestId('modal-error')).toBeVisible();
    await expect(modal).toBeVisible();
    await expect(page.getByTestId('toast-recorded')).toHaveCount(0);

    await modal.getByTestId('record-save').click();
    await expect(modal).toBeHidden();
    await expect(page.getByTestId('toast-recorded')).toContainText('Intervention enregistrée');
    await expect(row(page, 'Entretien annuel')).toHaveAttribute('data-status', 'ok');
  });

  test('M3 (create): date prefilled, required and not in the future; memo, cost and provider are saved', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Ramonage' }); // no intervention yet: « À renseigner »
    await openDevice(page, s, deviceId);

    // P10 keeps a ⋯ menu for « Modifier » / « Supprimer », but « Fait à une autre date… » is gone.
    await row(page, 'Ramonage').getByTestId('maintenance-row-menu').click();
    await expect(page.getByTestId('menu-edit-type')).toBeVisible();
    await expect(page.getByTestId('menu-done-other-date')).toHaveCount(0);
    await page.keyboard.press('Escape');

    await row(page, 'Ramonage').getByTestId('add-intervention').click();

    const modal = page.getByTestId('record-modal');
    const save = modal.getByTestId('record-save');
    await expect(modal.getByTestId('record-delete')).toHaveCount(0); // create mode
    await expect(modal.getByTestId('record-date')).toHaveValue(localToday());
    await expect(save).toBeEnabled(); // prefilled date: two taps are enough

    await modal.getByTestId('record-date').fill('');
    await expect(save).toBeDisabled(); // the date stays required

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

    const post = page.waitForResponse(r => r.url().includes('/interventions') && r.request().method() === 'POST');
    await save.click();
    expect((await post).status()).toBe(201);
    await expect(page.getByTestId('toast-recorded')).toContainText('Intervention enregistrée');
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
    const put = page.waitForResponse(r => /\/interventions\/[a-f0-9-]+(\?.*)?$/.test(r.url()) && r.request().method() === 'PUT');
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

  test('M4: an « Autre » frequency is entered under the phrase; the type is created with no « Dernière intervention »', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel' });
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await expect(modal.getByRole('heading', { name: 'Nouvel entretien' })).toBeVisible();
    const save = modal.getByTestId('type-save');
    await expect(save).toBeDisabled(); // name required
    await expect(modal.getByTestId('type-freq')).toHaveValue('12'); // « Tous les 1 an » by default
    await expect(modal.getByTestId('type-freq').locator('option:checked')).toHaveText('Tous les 1 an');
    await expect(modal.getByTestId('type-mode').locator('option:checked')).toHaveText('après la dernière intervention');

    await modal.getByTestId('type-name').fill('Contrôle pression');
    await modal.getByTestId('type-freq').selectOption('other');
    // « Autre… » opens on a valid « 1 mois »: the schedule choice is there and the form can be saved at once.
    await expect(modal.getByTestId('type-other-count')).toHaveValue('1');
    await expect(modal.getByTestId('type-mode')).toBeVisible();
    await expect(save).toBeEnabled();
    await modal.getByTestId('type-other-count').fill('');
    await expect(save).toBeDisabled(); // emptied n
    await modal.getByTestId('type-other-count').fill('18');
    await expect(save).toBeEnabled();
    // « Dernière intervention » is not asked here any more (it stays in the first set-up).
    await expect(modal.getByTestId('type-last')).toHaveCount(0);

    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await save.click();
    const body = (await post).request().postDataJSON();
    expect(body).toMatchObject({ name: 'Contrôle pression', intervalMonths: 18 });
    expect(body.lastInterventionDate ?? null).toBeNull();

    await expect(modal).toBeHidden();
    await expect(row(page, 'Contrôle pression').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 18 mois');
    await expect(page.getByTestId('history-row').filter({ hasText: 'Contrôle pression' })).toHaveCount(0);
  });

  test('M4 « Prochaine échéance » only exists in « À date fixe » (#492): no line, no skeleton and no preview call after the last intervention; from the API, polite and absent when the call fails', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    const previewCalls: string[] = [];
    page.on('request', r => { if (r.url().includes('/maintenances/preview') && r.method() === 'POST') previewCalls.push(r.postData() ?? ''); });

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Aperçu');
    await expect(modal.getByTestId('type-mode')).toHaveValue('AfterLastTime');
    // « Après la dernière intervention »: no intervention, so never a due date: no line, no skeleton, no call (waited past the 300 ms debounce).
    await modal.getByTestId('type-freq').selectOption('6');
    await page.waitForTimeout(800);
    await expect(modal.getByTestId('type-next-due-region')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    await expect(modal.locator('.hf-skeleton')).toHaveCount(0);
    await expect(modal).not.toContainText('À renseigner');
    expect(previewCalls).toHaveLength(0);

    // « À date fixe »: the API computes it: one POST /maintenances/preview carrying what the form stands for (no intervention date), no write.
    const previewCall = page.waitForRequest(r => r.url().includes('/maintenances/preview') && r.method() === 'POST');
    await modal.getByTestId('type-freq').selectOption('1');
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await modal.getByTestId('type-anchor-day').fill('15');
    const previewBody = (await previewCall).postDataJSON();
    expect(previewBody).toMatchObject({ items: [{ intervalMonths: 1, scheduleMode: 'FixedDate', anchorDay: 15 }] });
    expect(previewBody.items[0].lastInterventionDate ?? null).toBeNull();
    expect(previewBody.items[0].lastIntervention).toBeUndefined(); // the former { kind } choice is gone
    await expect(modal.getByTestId('type-next-due-region')).toHaveAttribute('aria-live', 'polite');
    // The value settles once the API has answered (no loading state left behind): a date, never « À renseigner ».
    await expect(modal.getByTestId('type-next-due')).toHaveAttribute('data-loading', 'false');
    await expect(modal.getByTestId('type-next-due')).toContainText('Prochaine échéance :');
    await expect(modal.getByTestId('type-next-due')).not.toContainText('À renseigner');

    // Back to « Après la dernière intervention »: the line goes away and nothing is asked again.
    await modal.getByTestId('type-mode').selectOption('AfterLastTime');
    await expect(modal.getByTestId('type-next-due-region')).toHaveCount(0);
    await page.waitForTimeout(800);
    const callsBefore = previewCalls.length;
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    expect(previewCalls).toHaveLength(callsBefore);

    // And back again: the line comes back (and there is no fixed-date summary, #499).
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await expect(modal.getByTestId('type-anchor-day')).toBeVisible();
    await expect(modal.getByTestId('type-fixed-summary')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toContainText('Prochaine échéance :');
    await expect(modal.getByTestId('type-next-due')).toHaveAttribute('data-loading', 'false');

    // Offline or in error: no preview at all, and nothing blocks saving.
    await page.route('**/api/v1/maintenances/preview*', route => route.abort());
    await modal.getByTestId('type-anchor-day').fill('20');
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    await expect(modal.getByTestId('type-save')).toBeEnabled();
    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).status()).toBe(201);
    await expect(modal).toBeHidden();
    await expect(row(page, 'Aperçu')).toBeVisible();
  });

  test('M4 « Prochaine échéance » shows a skeleton in place of the value while the API computes it, with no layout shift (#488, #492: date fixe only)', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);
    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Squelette');
    await modal.getByTestId('type-freq').selectOption('1');
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await modal.getByTestId('type-anchor-day').fill('15');
    const region = modal.getByTestId('type-next-due-region');
    const nextDue = modal.getByTestId('type-next-due');
    await expect(nextDue).toHaveAttribute('data-loading', 'false');
    await expect(nextDue).toContainText('Prochaine échéance :');
    await expect(nextDue).not.toContainText('À renseigner');
    await expect(region).toHaveAttribute('aria-busy', 'false');
    const settled = await nextDue.boundingBox();

    // Hold the API answer: the label stays, a decorative skeleton replaces the value (no stale value, no jump).
    let release!: () => void;
    const gate = new Promise<void>(resolve => { release = resolve; });
    await page.route('**/api/v1/maintenances/preview*', async route => { await gate; await route.continue(); });
    await modal.getByTestId('type-anchor-day').fill('16');
    await expect(region).toHaveAttribute('aria-busy', 'true');
    await expect(region).toHaveAttribute('aria-live', 'polite');
    await expect(nextDue).toHaveAttribute('data-loading', 'true');
    await expect(nextDue).toContainText('Prochaine échéance :');
    const skeleton = nextDue.locator('.hf-skeleton');
    await expect(skeleton).toBeVisible();
    await expect(skeleton).toHaveAttribute('aria-hidden', 'true');
    const loading = await nextDue.boundingBox();
    expect(loading!.height).toBe(settled!.height);
    expect(loading!.y).toBe(settled!.y);
    await expect(modal.getByTestId('type-save')).toBeEnabled(); // typing and saving are never blocked

    release();
    await expect(nextDue).toHaveAttribute('data-loading', 'false');
    await expect(nextDue).toContainText('Prochaine échéance :');
    await expect(skeleton).toHaveCount(0);
    await expect(region).toHaveAttribute('aria-busy', 'false');
    const after = await nextDue.boundingBox();
    expect(after!.height).toBe(settled!.height);
    expect(after!.y).toBe(settled!.y);

    // In error: the skeleton goes away and no line is left.
    await page.unroute('**/api/v1/maintenances/preview*');
    await page.route('**/api/v1/maintenances/preview*', route => route.fulfill({ status: 500, contentType: 'application/json', body: '{}' }));
    await modal.getByTestId('type-anchor-day').fill('17');
    await expect(nextDue).toHaveCount(0);
    await expect(modal.locator('.hf-skeleton')).toHaveCount(0);
    await expect(modal.getByTestId('type-save')).toBeEnabled();

    // « Après la dernière intervention »: no skeleton either, the whole line is gone.
    await modal.getByTestId('type-mode').selectOption('AfterLastTime');
    await expect(region).toHaveCount(0);
    await expect(modal.locator('.hf-skeleton')).toHaveCount(0);
  });

  test('M4 phrase: « Autre… » and « Sans période » change the phrase, the memo is behind a link, two buttons in creation', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Détartrage');

    // The phrase is two native selects; « Prochaine échéance » only exists in « À date fixe » (see below): none after the last intervention (#492).
    await expect(modal.getByTestId('type-freq')).toHaveAccessibleName('Fréquence');
    await expect(modal.getByTestId('type-mode')).toHaveAccessibleName('Planification');
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    await expect(modal.getByTestId('type-other')).toHaveCount(0);

    // « Autre… » → « Tous les [n] [mois|ans] » under the phrase.
    await modal.getByTestId('type-freq').selectOption('other');
    await expect(modal.getByTestId('type-other')).toBeVisible();
    await modal.getByTestId('type-freq').selectOption('24');
    await expect(modal.getByTestId('type-other')).toHaveCount(0);

    // « Sans période »: the planification element goes away (and there is still no « Prochaine échéance »).
    await modal.getByTestId('type-freq').selectOption('none');
    await expect(modal.getByTestId('type-freq').locator('option:checked')).toHaveText('Sans période');
    await expect(modal.getByTestId('type-mode')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toHaveCount(0);
    await modal.getByTestId('type-freq').selectOption('12');
    await expect(modal.getByTestId('type-mode')).toBeVisible();

    // « À date fixe »: the date field alone, no phrase read back under it (#499); the picked year is always carried (ADR-004).
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await expect(modal.getByTestId('type-anchor-date')).toBeVisible();
    await modal.getByTestId('type-anchor-date').fill('2026-10-01');
    await expect(modal.getByTestId('type-fixed-summary')).toHaveCount(0);
    await modal.getByTestId('type-freq').selectOption('1');
    await modal.getByTestId('type-anchor-day').fill('15');
    await expect(modal.getByTestId('type-anchor-day')).toHaveValue('15');
    await expect(modal.getByTestId('type-fixed-summary')).toHaveCount(0);
    await modal.getByTestId('type-mode').selectOption('AfterLastTime');
    await expect(modal.getByTestId('type-anchor-day')).toHaveCount(0);

    // The memo and its warning only exist behind « + Ajouter un mémo ».
    await expect(modal.getByTestId('type-memo')).toHaveCount(0);
    await expect(modal).not.toContainText('données sensibles');
    await modal.getByTestId('type-memo-add').click();
    await expect(modal.getByTestId('type-memo')).toBeFocused();
    await expect(modal.getByTestId('type-memo-add')).toHaveCount(0);
    await expect(modal).toContainText("N'indiquez pas de données sensibles");

    // Two buttons in creation, both disabled while the name is empty.
    await expect(modal.getByTestId('type-save')).toHaveText("Ajouter l'entretien");
    await expect(modal.getByTestId('type-save-intervention')).toHaveText("Ajouter l'entretien et encoder une intervention");
    await modal.getByTestId('type-name').fill('');
    await expect(modal.getByTestId('type-save')).toBeDisabled();
    await expect(modal.getByTestId('type-save-intervention')).toBeDisabled();
  });

  test('M4 « Ajouter l\'entretien »: created alone, no intervention: « À renseigner », no due date', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Détartrage');
    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    const body = (await post).request().postDataJSON();
    expect(body).toMatchObject({ name: 'Détartrage', intervalMonths: 12, scheduleMode: 'AfterLastTime' });
    expect(body.lastInterventionDate ?? null).toBeNull();

    await expect(modal).toBeHidden();
    await expect(page.getByTestId('record-modal')).toHaveCount(0);
    const r = row(page, 'Détartrage');
    await expect(r).toBeVisible();
    // No intervention, « Après la dernière fois »: no guessed due date, no status, a neutral « À renseigner ».
    await expect(r).toHaveAttribute('data-status', 'none');
    await expect(r).toContainText('À renseigner');
    await expect(r.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    const res = await request.get(`${API_URL}/api/v1/devices/${deviceId}`, {
      headers: { Authorization: `Bearer ${s.token}` },
    });
    const type = (await res.json()).maintenances.find((t: { name: string }) => t.name === 'Détartrage');
    expect(type.nextDueDate ?? null).toBeNull();
    expect(type.status).toBe('to_fill');
    await expect(page.getByTestId('history-row')).toHaveCount(0);
  });

  test('M4 « Ajouter l\'entretien et encoder une intervention »: created, M3 opens for it, the intervention recalculates the due date', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Détartrage');
    await modal.getByTestId('type-freq').selectOption('6');
    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save-intervention').click();
    expect((await post).request().postDataJSON()).toMatchObject({ name: 'Détartrage', intervalMonths: 6 });

    // M4 is closed, the type exists, and M3 is open for it (focus inside it).
    await expect(modal).toBeHidden();
    const record = page.getByTestId('record-modal');
    await expect(record).toBeVisible();
    await expect(record.getByRole('heading', { name: 'Détartrage' })).toBeVisible();
    await expect(row(page, 'Détartrage')).toBeVisible();
    await expect(record.locator(':focus')).toHaveCount(1);

    await record.getByTestId('record-date').fill(isoDaysAgo(10));
    await record.getByTestId('record-note').fill('Premier passage');
    await record.getByTestId('record-save').click();
    await expect(record).toBeHidden();
    await expect(page.getByTestId('toast-recorded')).toContainText('Intervention enregistrée');
    await expect(page.getByTestId('history-row')).toHaveCount(1);
    // Last done 10 days ago, every 6 months → due in about 5 months (it was « À renseigner » before the intervention).
    // (« Dernier : … » is only shown for « Sans période »; a periodic type shows its due date.)
    await expect(row(page, 'Détartrage')).toContainText(/À jour/);
    await expect(row(page, 'Détartrage')).not.toContainText('À renseigner');
  });

  test('M4 « … et encoder une intervention »: cancelling M3 leaves the type created', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Détartrage');
    await modal.getByTestId('type-save-intervention').click();

    const record = page.getByTestId('record-modal');
    await expect(record).toBeVisible();
    await record.getByRole('button', { name: /annuler/i }).click();
    await expect(record).toBeHidden();
    await expect(row(page, 'Détartrage')).toBeVisible();
    await expect(page.getByTestId('history-row')).toHaveCount(0);
  });

  test('M4 edit changes the frequency; M6 deletes the maintenance', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel' });
    await createType(request, s, deviceId, { name: 'Contrôle pression', intervalMonths: 6 });
    await openDevice(page, s, deviceId);

    await row(page, 'Contrôle pression').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    const modal = page.getByTestId('type-modal');
    await expect(modal.getByRole('heading', { name: "Modifier l'entretien" })).toBeVisible();
    await expect(modal.getByTestId('type-freq')).toHaveValue('6');
    await expect(modal.getByTestId('type-save-intervention')).toHaveCount(0); // creation only: one « Enregistrer » button
    await modal.getByTestId('type-freq').selectOption('24');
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

    // Today as the browser sees it (the date the app sends as `today`), and the 1st of this month / of the next one
    // (calendar days, as the API returns them: yyyy-MM-dd).
    const now = new Date();
    const [y, m, d] = [now.getFullYear(), now.getMonth() + 1, now.getDate()];
    const first = (offset: number) => new Date(Date.UTC(y, m - 1 + offset, 1));
    const iso = (date: Date) => date.toISOString().slice(0, 10);
    const dueFromApi = async () => {
      const res = await request.get(`${API_URL}/api/v1/devices/${deviceId}`, {
        headers: { Authorization: `Bearer ${s.token}` },
      });
      const type = (await res.json()).maintenances.find((t: { name: string }) => t.name === 'Relevé compteur');
      return type.nextDueDate as string;
    };

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Relevé compteur');
    // « après la dernière intervention » is the default.
    await expect(modal.getByTestId('type-mode')).toHaveValue('AfterLastTime');
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);

    // The phrase: the frequency comes first, then the planification (every frequency but « Sans période »).
    const freqBox = await modal.getByTestId('type-freq').boundingBox();
    const modeBox = await modal.getByTestId('type-mode').boundingBox();
    expect(freqBox!.x).toBeLessThan(modeBox!.x);
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await expect(modal.getByTestId('type-anchor')).toBeVisible();
    // « 2 ans » offers the mode too, and every frequency but 1 mois takes one date picker (no day / month / year fields).
    await modal.getByTestId('type-freq').selectOption('24');
    await expect(modal.getByTestId('type-mode')).toHaveValue('FixedDate');
    await expect(modal.getByTestId('type-anchor-date')).toBeVisible();
    await expect(modal.getByTestId('type-anchor-day')).toHaveCount(0);
    await modal.getByTestId('type-freq').selectOption('12');
    await expect(modal.getByTestId('type-mode')).toHaveValue('FixedDate');
    await expect(modal.getByTestId('type-anchor-date')).toBeVisible();
    await modal.getByTestId('type-mode').selectOption('AfterLastTime');
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await modal.getByTestId('type-freq').selectOption('1');
    await expect(modal.getByTestId('type-mode')).toHaveValue('FixedDate'); // kept across 1 mois…1 an
    await expect(modal.getByTestId('type-anchor-date')).toHaveCount(0); // the day of the month alone in monthly
    await expect(modal.getByTestId('type-anchor-day')).toBeVisible();

    // No day: the error shows under the field and nothing is sent.
    let posted = false;
    page.on('request', r => { if (r.method() === 'POST' && /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url())) posted = true; });
    await modal.getByTestId('type-save').click();
    await expect(modal.getByTestId('type-anchor-day-error')).toHaveText('Indiquez le jour du mois.');
    expect(posted).toBe(false);

    await modal.getByTestId('type-anchor-day').fill('1');
    await expect(modal.getByTestId('type-anchor-day-error')).toHaveCount(0);
    await expect(modal.getByTestId('type-next-due')).toContainText('Prochaine échéance');

    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({
      name: 'Relevé compteur', intervalMonths: 1, scheduleMode: 'FixedDate', anchorDay: 1,
    });
    await expect(modal).toBeHidden();

    const fixedRow = row(page, 'Relevé compteur');
    await expect(fixedRow.getByTestId('maintenance-row-subtitle')).toHaveText('Le 1er de chaque mois');
    await expect(fixedRow.getByTestId('maintenance-row-fixed-badge')).toHaveText('À date fixe');
    // No intervention: the first occurrence of the grid on or after today (today included), not a guessed date.
    const firstDue = new Date(await dueFromApi());
    expect(firstDue.getUTCDate()).toBe(1);
    const inDays = (firstDue.getTime() - Date.UTC(y, m - 1, d)) / 86_400_000;
    expect(inDays).toBeGreaterThanOrEqual(0);
    expect(inDays).toBeLessThanOrEqual(31);
    // « Après la dernière fois »: no badge, same wording as before.
    await expect(row(page, 'Entretien annuel').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les ans');
    await expect(row(page, 'Entretien annuel').getByTestId('maintenance-row-fixed-badge')).toHaveCount(0);

    // « Ajouter une intervention » today (M3 is prefilled with today): the occurrence nearest to today is covered, the due date stays on the grid (a 1st).
    await fixedRow.getByTestId('add-intervention').click();
    await page.getByTestId('record-save').click();
    await expect(page.getByTestId('toast-recorded')).toBeVisible();
    const daysInMonth = new Date(Date.UTC(y, m, 0)).getUTCDate();
    const covered = d - 1 < daysInMonth - d + 1 ? first(0) : first(1);
    await expect.poll(dueFromApi).toBe(iso(new Date(Date.UTC(covered.getUTCFullYear(), covered.getUTCMonth() + 1, 1))));

    // Edit: the mode and the anchor are pre-filled; going back to « Après la dernière fois » drops the badge.
    await fixedRow.getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-mode')).toHaveValue('FixedDate');
    await expect(modal.getByTestId('type-anchor-day')).toHaveValue('1');
    await expect(modal.getByTestId('type-freq')).toHaveValue('1');
    await modal.getByTestId('type-mode').selectOption('AfterLastTime');
    const put = page.waitForResponse(r => /\/maintenances\/[a-f0-9-]+(\?.*)?$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('type-save').click();
    expect((await put).request().postDataJSON()).toMatchObject({ scheduleMode: 'AfterLastTime', anchorDay: null });
    await expect(page.getByTestId('toast-changes-saved')).toBeVisible();
    await expect(fixedRow.getByTestId('maintenance-row-fixed-badge')).toHaveCount(0);
    await expect(fixedRow.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les mois');
  });

  test('M4 « Fréquence » then « Planification »: monthly after the last time, and the right frequency when editing', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Mensuel', intervalMonths: 1 });
    await createType(request, s, deviceId, { name: 'Annuel perso', intervalMonths: 12 });
    await createType(request, s, deviceId, { name: 'Dix-huit mois', intervalMonths: 18 });
    await createType(request, s, deviceId, { name: 'Sans période', intervalMonths: null });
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
    await expect(modal.getByTestId('type-freq')).toHaveValue('1');
    await expect(modal.getByTestId('type-mode')).toHaveValue('AfterLastTime');
    await close();
    // An « Autre » of 12 months opens on « 1 an ».
    await edit('Annuel perso');
    await expect(modal.getByTestId('type-freq')).toHaveValue('12');
    await close();
    // Any other duration: « Autre » with the count and the unit; planification offered, after the last time.
    await edit('Dix-huit mois');
    await expect(modal.getByTestId('type-freq')).toHaveValue('other');
    await expect(modal.getByTestId('type-other-count')).toHaveValue('18');
    await expect(modal.getByTestId('type-mode')).toHaveValue('AfterLastTime');
    await expect(modal.getByTestId('type-mode')).toBeVisible();
    await close();
    // « Aucune » (« Sans période ») is a choice of the control; no planification.
    await edit('Sans période');
    await expect(modal.getByTestId('type-freq')).toHaveValue('none');
    await expect(modal.getByTestId('type-mode')).toHaveCount(0);
    await close();

    // Creating a 1 mois type after the last time sends intervalMonths 1, with no anchor.
    await page.getByTestId('add-maintenance-type').click();
    await modal.getByTestId('type-name').fill('Filtre');
    await modal.getByTestId('type-freq').selectOption('1');
    await expect(modal.getByTestId('type-mode')).toHaveValue('AfterLastTime');
    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({ name: 'Filtre', intervalMonths: 1, scheduleMode: 'AfterLastTime', anchorDay: null });
  });

  // « À date fixe » with the date picker (#463): one date for every frequency but 1 mois.
  test('M4 « À date fixe » 2 ans: one date picker, the year sets the phase, the grid is sent and reopens as saved', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Contrôle du circuit');
    await modal.getByTestId('type-freq').selectOption('24');
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    // Empty at first; no month nor year field; saving is refused until a date is chosen.
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('');
    await expect(modal.getByTestId('type-anchor-date')).toHaveAttribute('aria-label', 'Date de la première échéance');
    await expect(modal.getByTestId('type-anchor-date')).toHaveAttribute('min', '2000-01-01');
    await expect(modal.getByTestId('type-anchor-month')).toHaveCount(0);
    await expect(modal.getByTestId('type-anchor-year')).toHaveCount(0);
    let posted = false;
    page.on('request', r => { if (r.method() === 'POST' && /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url())) posted = true; });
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

    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({
      name: 'Contrôle du circuit', intervalMonths: 24, scheduleMode: 'FixedDate', anchorDay: 1, anchorMonth: 11, anchorYear: 2031,
    });
    await expect(modal).toBeHidden();
    const created = row(page, 'Contrôle du circuit');
    await expect(created.getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 2 ans, à partir du 1er novembre 2031');
    await expect(created.getByTestId('maintenance-row-fixed-badge')).toHaveText('À date fixe');

    // Reopened as saved: the date picker shows the stored reference date.
    await created.getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-freq')).toHaveValue('24');
    await expect(modal.getByTestId('type-mode')).toHaveValue('FixedDate');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2031-11-01');
    // The frequency changes, the date stays. The year of the picked date is always sent; the backend drops it for « 1 an ».
    await modal.getByTestId('type-freq').selectOption('12');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2031-11-01');
    await modal.getByTestId('type-anchor-date').fill('2026-12-01');
    const put = page.waitForResponse(r => /\/maintenances\/[a-f0-9-]+(\?.*)?$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('type-save').click();
    expect((await put).request().postDataJSON()).toMatchObject({
      intervalMonths: 12, scheduleMode: 'FixedDate', anchorDay: 1, anchorMonth: 12, anchorYear: 2026,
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
    await modal.getByTestId('type-mode').selectOption('FixedDate'); // 1 an (default)
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('');
    await modal.getByTestId('type-anchor-date').fill('2026-10-01');
    // 1 an → 6 mois → 2 ans: the date stays.
    await modal.getByTestId('type-freq').selectOption('6');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2026-10-01');
    await modal.getByTestId('type-freq').selectOption('24');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2026-10-01');
    // → 1 mois: the day of the date is taken; back to another frequency: the date field is empty.
    await modal.getByTestId('type-freq').selectOption('1');
    await expect(modal.getByTestId('type-anchor-day')).toHaveValue('1');
    await expect(modal.getByTestId('type-anchor-date')).toHaveCount(0);
    await modal.getByTestId('type-freq').selectOption('12');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('');
    await modal.getByTestId('type-anchor-date').fill('2027-10-01');

    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({
      name: 'Ramonage', intervalMonths: 12, scheduleMode: 'FixedDate', anchorDay: 1, anchorMonth: 10, anchorYear: 2027,
    });
    await expect(modal).toBeHidden();
    const created = row(page, 'Ramonage');
    await expect(created.getByTestId('maintenance-row-subtitle')).toHaveText('Chaque année le 1er octobre');

    // Reopened on the stored anchor (current year, the backend keeps none for 1 an). Saving the name alone sends the stored anchor again.
    await created.getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    const value = await modal.getByTestId('type-anchor-date').inputValue();
    expect(value).toMatch(/^\d{4}-10-01$/);
    await modal.getByTestId('type-name').fill('Ramonage du conduit');
    const put = page.waitForResponse(r => /\/maintenances\/[a-f0-9-]+(\?.*)?$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('type-save').click();
    expect((await put).request().postDataJSON()).toMatchObject({ anchorDay: 1, anchorMonth: 10, anchorYear: null });
  });

  test('M4 « À date fixe » edit without touching the date keeps an anchor on the 31st', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Relevé trimestriel');
    await modal.getByTestId('type-freq').selectOption('3');
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await modal.getByTestId('type-anchor-date').fill('2026-01-31');
    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({ intervalMonths: 3, anchorDay: 31, anchorMonth: 1, anchorYear: 2026 });
    await expect(modal).toBeHidden();

    // The picker reopens on the stored anchor (the year the backend dropped is the current one): saving the name alone must not move the anchor.
    const created = row(page, 'Relevé trimestriel');
    await created.getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-anchor-date')).not.toHaveValue('');
    await modal.getByTestId('type-memo-add').click();
    await modal.getByTestId('type-memo').fill('Compteur du garage');
    const put = page.waitForResponse(r => /\/maintenances\/[a-f0-9-]+(\?.*)?$/.test(r.url()) && r.request().method() === 'PUT');
    await modal.getByTestId('type-save').click();
    expect((await put).request().postDataJSON()).toMatchObject({ anchorDay: 31, anchorMonth: 1, anchorYear: null });
  });

  test('M4 « À date fixe » Autre: every n months from a first occurrence, and the frequency back to « Aucune » forgets the schedule', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Filtre à air');
    await modal.getByTestId('type-freq').selectOption('other');
    // « Autre » opens on « 1 mois »: the planification is offered at once.
    await expect(modal.getByTestId('type-mode')).toBeVisible();
    await modal.getByTestId('type-other-count').fill('18');
    await expect(modal.getByTestId('type-mode')).toHaveValue('AfterLastTime');
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await expect(modal.getByTestId('type-anchor-date')).toBeVisible();
    await modal.getByTestId('type-anchor-date').fill('2026-01-15');

    // Back to « Aucune »: no schedule, no anchor, no year; « Autre » again keeps nothing of it.
    await modal.getByTestId('type-freq').selectOption('none');
    await expect(modal.getByTestId('type-mode')).toHaveCount(0);
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);
    await modal.getByTestId('type-freq').selectOption('other');
    await expect(modal.getByTestId('type-other-count')).toHaveValue('18'); // the interval is kept, the anchor is not
    await expect(modal.getByTestId('type-mode')).toHaveValue('AfterLastTime');
    await expect(modal.getByTestId('type-anchor')).toHaveCount(0);

    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await modal.getByTestId('type-anchor-date').fill('2026-01-15');
    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await post).request().postDataJSON()).toMatchObject({
      name: 'Filtre à air', intervalMonths: 18, scheduleMode: 'FixedDate', anchorDay: 15, anchorMonth: 1, anchorYear: 2026,
    });
    await expect(modal).toBeHidden();
    await expect(row(page, 'Filtre à air').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 18 mois, à partir du 15 janvier 2026');

    // « Aucune » sent from a form that had a schedule: nothing of the period goes along.
    await page.getByTestId('add-maintenance-type').click();
    await modal.getByTestId('type-name').fill('Piles');
    await modal.getByTestId('type-freq').selectOption('24');
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    await modal.getByTestId('type-anchor-date').fill('2027-10-01');
    await modal.getByTestId('type-freq').selectOption('none');
    const postNone = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    expect((await postNone).request().postDataJSON()).toMatchObject({
      intervalMonths: null, scheduleMode: 'AfterLastTime', anchorDay: null, anchorMonth: null, anchorYear: null,
    });
  });

  test('M4 « À date fixe » Autre = 1 mois asks the day alone, like « Tous les 1 mois » (#498): preview, save, and the field follows the interval', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await openDevice(page, s, deviceId);

    await page.getByTestId('add-maintenance-type').click();
    const modal = page.getByTestId('type-modal');
    await modal.getByTestId('type-name').fill('Filtre mensuel');
    await modal.getByTestId('type-freq').selectOption('other');
    await expect(modal.getByTestId('type-other-count')).toHaveValue('1');
    await modal.getByTestId('type-mode').selectOption('FixedDate');
    // Autre = 1 mois: the day of the month alone, never the date picker.
    await expect(modal.getByTestId('type-anchor-day')).toBeVisible();
    await expect(modal.getByTestId('type-anchor-date')).toHaveCount(0);
    await modal.getByTestId('type-anchor-day').fill('10');
    await expect(modal.getByTestId('type-next-due')).toHaveAttribute('data-loading', 'false');
    await expect(modal.getByTestId('type-next-due')).toContainText('Prochaine échéance');
    await expect(modal.getByTestId('type-anchor-preview-error')).toHaveCount(0);

    // 1 → 3 months: the date picker, empty; 3 → 1: the day of the date entered is taken.
    await modal.getByTestId('type-other-count').fill('3');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('');
    await expect(modal.getByTestId('type-anchor-day')).toHaveCount(0);
    await modal.getByTestId('type-anchor-date').fill('2027-05-17');
    await modal.getByTestId('type-other-count').fill('1');
    await expect(modal.getByTestId('type-anchor-day')).toHaveValue('17');
    await expect(modal.getByTestId('type-anchor-date')).toHaveCount(0);
    // The unit counts too: 1 year = 12 months → the date picker.
    await modal.getByTestId('type-other-unit').selectOption('years');
    await expect(modal.getByTestId('type-anchor-date')).toBeVisible();
    await modal.getByTestId('type-other-unit').selectOption('months');
    await expect(modal.getByTestId('type-anchor-day')).toHaveValue('17'); // the date was empty: the day stays
    await modal.getByTestId('type-anchor-day').fill('10');

    const post = page.waitForResponse(r => /\/devices\/[a-f0-9-]+\/maintenances(\?.*)?$/.test(r.url()) && r.request().method() === 'POST');
    await modal.getByTestId('type-save').click();
    const response = await post;
    expect(response.status()).toBe(201);
    expect(response.request().postDataJSON()).toMatchObject({
      intervalMonths: 1, scheduleMode: 'FixedDate', anchorDay: 10, anchorMonth: null, anchorYear: null,
    });
    await expect(modal).toBeHidden();
    await expect(row(page, 'Filtre mensuel').getByTestId('maintenance-row-subtitle')).toHaveText('Le 10 de chaque mois');
  });

  test('M4 reopens an existing 2 ans / Autre « À date fixe » type with its frequency and reference date', async ({ page, request }) => {
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, {
      name: 'Circuit', intervalMonths: 24, scheduleMode: 'FixedDate', anchorDay: 10, anchorMonth: 3, anchorYear: 2028,
    });
    await createType(request, s, deviceId, {
      name: 'Filtre', intervalMonths: 18, scheduleMode: 'FixedDate', anchorDay: 15, anchorMonth: 1, anchorYear: 2026,
    });
    await openDevice(page, s, deviceId);
    await expect(row(page, 'Circuit').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 2 ans, à partir du 10 mars 2028');
    await expect(row(page, 'Filtre').getByTestId('maintenance-row-subtitle')).toHaveText('Tous les 18 mois, à partir du 15 janvier 2026');

    const modal = page.getByTestId('type-modal');
    await row(page, 'Circuit').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-freq')).toHaveValue('24');
    await expect(modal.getByTestId('type-mode')).toHaveValue('FixedDate');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2028-03-10');
    await page.keyboard.press('Escape');
    await expect(modal).toBeHidden();

    await row(page, 'Filtre').getByTestId('maintenance-row-menu').click();
    await page.getByTestId('menu-edit-type').click();
    await expect(modal.getByTestId('type-freq')).toHaveValue('other');
    await expect(modal.getByTestId('type-other-count')).toHaveValue('18');
    await expect(modal.getByTestId('type-mode')).toHaveValue('FixedDate');
    await expect(modal.getByTestId('type-anchor-date')).toHaveValue('2026-01-15');
  });

  // The phrase: both selects stay inside the modal, 44 px tall, their selected text is not cut, from 320 px up, in French and in English;
  // the footer buttons are not truncated either.
  for (const locale of ['fr', 'en']) {
    for (const width of [320, 375, 768, 1280]) {
      test(`M4 phrase and buttons fit at ${width} px (${locale})`, async ({ page, request }) => {
        await page.setViewportSize({ width, height: 800 });
        const { s, deviceId } = await seedDevice(request);
        await openAs(page, s, `/${locale}/devices/${deviceId}`);
        await expect(page.getByTestId('add-maintenance-type')).toBeVisible();
        await page.getByTestId('add-maintenance-type').click();
        const modal = page.getByTestId('type-modal');
        await expect(modal.getByTestId('type-freq')).toBeVisible();

        const measure = async (testId: string) => modal.getByTestId(testId).evaluate(el => {
          const box = el.getBoundingClientRect();
          const panel = el.closest('[role="dialog"]')!.getBoundingClientRect();
          return {
            height: box.height,
            inside: box.left >= panel.left - 0.5 && box.right <= panel.right + 0.5,
            // The text must fit in the control (a select clips its label without any scrollbar).
            clipped: el.scrollWidth > el.clientWidth + 1,
          };
        });
        for (const id of ['type-freq', 'type-mode', 'type-save', 'type-save-intervention']) {
          const m = await measure(id);
          expect(m.inside, id).toBe(true);
          expect(m.clipped, id).toBe(false);
          if (id.startsWith('type-freq') || id === 'type-mode') expect(m.height, id).toBeGreaterThanOrEqual(43.5); // 44 px touch target
        }
      });
    }
  }

  test('Mobile: status under the subtitle, 44 px button with the short label, M3 then a toast without actions', async ({ page, request }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    const { s, deviceId } = await seedDevice(request);
    await createType(request, s, deviceId, { name: 'Entretien annuel', lastInterventionDate: monthsAgo(24) });
    await openDevice(page, s, deviceId);

    const r = row(page, 'Entretien annuel');
    // P10: the ⋯ menu stays visible on mobile (specs/ux README §6), 32 × 44 touch target.
    const menu = r.getByTestId('maintenance-row-menu');
    await expect(menu).toBeVisible();
    expect((await menu.boundingBox())!.height).toBeGreaterThanOrEqual(44);
    await menu.focus();
    await page.keyboard.press('Enter');
    await expect(page.getByTestId('menu-edit-type')).toBeVisible();
    await expect(page.getByTestId('menu-delete-type')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(page.getByTestId('menu-edit-type')).toHaveCount(0);

    // Under 640 px the label is the short « Intervention », the same plus icon.
    const add = r.getByTestId('add-intervention');
    await expect(add).toHaveText('Intervention', { useInnerText: true });
    await expect(add).toHaveAccessibleName(/Ajouter une intervention — Entretien annuel/);
    const box = await add.boundingBox();
    expect(box!.height).toBeGreaterThanOrEqual(44);

    await add.click();
    await page.getByTestId('record-save').click();
    const toast = page.getByTestId('toast-recorded');
    await expect(toast).toContainText('Intervention enregistrée');
    await expect(toast.getByRole('button')).toHaveCount(0);
  });
});
