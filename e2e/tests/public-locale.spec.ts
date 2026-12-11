import { test, expect, registerViaApi, createHouseViaApi, createInvitationViaApi } from '../fixtures/auth';

// #430 · Language switch FR / EN on the public pages P01, P02, P03. For a visitor the language is the URL:
// the switch only changes the /{locale} prefix (query string kept), with no API call and no storage.
test.describe('Public language switch (P01, P02, P03)', () => {
  const SWITCH = 'language-options';

  test('P01: FR → EN → FR, and "/" (no prefix) → EN goes to /en', async ({ page }) => {
    await page.goto('/fr');
    await expect(page.getByTestId('landing-title')).toHaveText('Les entretiens de votre maison, au bon moment.');

    const group = page.getByTestId(SWITCH);
    await expect(group).toHaveAttribute('role', 'radiogroup');
    await expect(group).toHaveAttribute('aria-label', 'Langue');
    await expect(page.getByTestId('language-fr')).toHaveAttribute('aria-checked', 'true');
    await expect(page.getByTestId('language-en')).toHaveAttribute('aria-checked', 'false');
    await expect(page.getByTestId('language-en')).toHaveText('EN');
    await expect(page.getByTestId('language-en')).toHaveAttribute('lang', 'en');

    await page.getByTestId('language-en').click();
    await expect(page).toHaveURL(/\/en\/?$/);
    await expect(page.getByTestId('landing-title')).toHaveText("Your house's maintenance, right on time.");
    await expect(page.getByTestId('language-en')).toHaveAttribute('aria-checked', 'true');
    await expect(page.getByTestId(SWITCH)).toHaveAttribute('aria-label', 'Language');

    // The active language does nothing.
    await page.getByTestId('language-en').click();
    await expect(page).toHaveURL(/\/en\/?$/);

    await page.getByTestId('language-fr').click();
    await expect(page).toHaveURL(/\/fr\/?$/);
    await expect(page.getByTestId('landing-title')).toHaveText('Les entretiens de votre maison, au bon moment.');

    // Root without prefix: French by default, EN leads to /en.
    await page.goto('/');
    await expect(page.getByTestId('landing-title')).toHaveText('Les entretiens de votre maison, au bon moment.');
    await page.getByTestId('language-en').click();
    await expect(page).toHaveURL(/\/en\/?$/);
    await expect(page.getByTestId('landing-title')).toHaveText("Your house's maintenance, right on time.");
  });

  test('P02: round trip keeps the query string (returnUrl)', async ({ page }) => {
    await page.goto('/fr/login?returnUrl=%2Ffr%2Fhouses');
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Bon retour');

    await page.getByTestId('language-en').click();
    await expect(page).toHaveURL(/\/en\/login\?returnUrl=%2Ffr%2Fhouses$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Welcome back');

    await page.getByTestId('language-fr').click();
    await expect(page).toHaveURL(/\/fr\/login\?returnUrl=%2Ffr%2Fhouses$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Bon retour');
  });

  test('P03: round trip, and the invitation survives the switch', async ({ page, request }) => {
    await page.goto('/fr/register');
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Créez votre compte');
    await page.getByTestId('language-en').click();
    await expect(page).toHaveURL(/\/en\/register$/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Create your account');
    await page.getByTestId('language-fr').click();
    await expect(page).toHaveURL(/\/fr\/register$/);

    const owner = await registerViaApi(request, { firstName: 'Marie', lastName: 'Dubois' });
    const houseId = await createHouseViaApi(request, owner.token, 'Maison des Lilas');
    const invitation = await createInvitationViaApi(request, owner.token, houseId, 'CollaboratorRW');

    await page.goto(`/fr/register?invitation=${invitation.token}`);
    await expect(page.getByTestId('register-invitation')).toContainText('Maison des Lilas');
    await page.getByTestId('language-en').click();
    await expect(page).toHaveURL(new RegExp(`/en/register\\?invitation=${invitation.token}$`));
    await expect(page.getByTestId('register-invitation')).toHaveText('You will join “Maison des Lilas”.');
    // The invited address is locked (readonly, not disabled: it stays submitted with the form).
    await expect(page.locator('input[type="email"]')).toHaveAttribute('readonly', '');
  });

  test('a visitor switch calls no API and stores nothing', async ({ page }) => {
    await page.goto('/fr/login');
    await expect(page.getByTestId('language-en')).toBeVisible();
    const apiCalls: string[] = [];
    page.on('request', (r) => { if (r.url().includes('/api/')) apiCalls.push(r.url()); });

    await page.getByTestId('language-en').click();
    await expect(page).toHaveURL(/\/en\/login$/);

    expect(apiCalls).toEqual([]);
    expect(await page.evaluate(() => document.cookie)).toBe('');
    expect(await page.evaluate(() => Object.keys(localStorage).filter((k) => /lang|locale/i.test(k)))).toEqual([]);
  });

  test('keyboard: Tab reaches the switch, Enter changes the language', async ({ page }) => {
    await page.goto('/fr/login');
    await page.getByTestId('language-fr').focus();
    await page.keyboard.press('Tab');
    await expect(page.getByTestId('language-en')).toBeFocused();
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/\/en\/login$/);
  });

  for (const path of ['/fr', '/fr/login', '/fr/register']) {
    test(`320 px: no horizontal overflow and 44 px targets on ${path}`, async ({ page }) => {
      await page.setViewportSize({ width: 320, height: 700 });
      await page.goto(path);
      await expect(page.getByTestId('language-en')).toBeVisible();

      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow).toBeLessThanOrEqual(0);
      const box = await page.getByTestId('language-en').boundingBox();
      expect(box!.height).toBeGreaterThanOrEqual(44);

      if (path === '/fr') {
        await expect(page.getByTestId('landing-header-login')).toBeVisible();
        await expect(page.getByTestId('landing-header-register')).toBeHidden();
      }
      if (path === '/fr/register') {
        // Own line, above the stepper, under the logo line.
        const counter = await page.getByTestId('step-counter').boundingBox();
        const sw = await page.getByTestId('language-en').boundingBox();
        expect(counter!.y).toBeGreaterThan(sw!.y + sw!.height - 1);
      }
    });
  }
});
