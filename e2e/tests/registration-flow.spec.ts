import { test, expect, createHouseViaApi, registerViaApi, addRefreshCookie, generateTestEmail } from '../fixtures/auth';
import { RegisterPage } from '../pages/register-page';
import { SetupPage } from '../pages/setup-page';
import { LoginPage } from '../pages/login-page';
import { isoDaysAhead } from '../fixtures/maintenance-seed';

const PASSWORD = 'TestPassword123!';
const API_URL = process.env.API_URL || 'http://localhost:5203';

/**
 * Onboarding without invitation: P03 Inscription → P05 Setup maison → P06 Setup équipements → P07.
 * Registration no longer creates a house: P05 is the only place where the first one is created.
 */
test.describe('Registration and setup', () => {
  test('Register → P05 → P06 → create 2 maintenance tasks → dashboard with toast', async ({ page }) => {
    const register = new RegisterPage(page);
    await register.goto();
    await page.waitForLoadState('networkidle');

    // Step 1/3, "Continuer" disabled until the terms are accepted.
    await expect(register.stepper).toBeVisible();
    await expect(register.registerButton).toBeDisabled();
    await expect(register.registerButton).toContainText('Continuer');

    await register.register('Jean', 'Dupont', generateTestEmail(), PASSWORD);
    await register.expectRegisterSuccess();

    // P05: step 2/3, name prefilled « Ma maison », tile in the colour of the first house (indigo).
    const setup = new SetupPage(page);
    await expect(page.getByRole('heading', { name: 'Votre maison' })).toBeVisible();
    await expect(page.getByTestId('setup-house-tile')).toHaveAttribute('data-house-color', 'indigo');
    await expect(setup.houseName).toHaveValue('Ma maison');
    const houseId = await setup.createHouse('Maison des Lilas', '12 rue des Lilas');

    // P06: no card checked, empty schedule, create disabled.
    await expect(page.getByRole('heading', { name: /qu'y a-t-il dans maison des lilas/i })).toBeVisible();
    await expect(setup.preview).toHaveCount(0);
    await expect(page.getByTestId('setup-preview-empty')).toBeVisible();
    await expect(setup.createTasks).toBeDisabled();

    await setup.chip('gasBoiler').click();
    await setup.chip('smokeDetector').click();
    await expect(setup.chip('gasBoiler')).toHaveAttribute('aria-pressed', 'true');
    // Three fields per checked card, prefilled from the catalogue.
    await expect(setup.taskName('gasBoiler')).toHaveValue('Entretien annuel');
    await expect(setup.frequency('gasBoiler')).toHaveValue('12');
    await expect(setup.createTasks).toContainText('Créer mes 2 entretiens');

    // « Date de la dernière intervention » is optional: one date field, empty, which does not block the creation.
    const lastYear = String(new Date().getFullYear() - 1);
    await expect(setup.lastDate('gasBoiler')).toHaveValue('');
    await expect(setup.lastDateHint('gasBoiler')).toHaveCount(0);
    await expect(setup.createTasks).toBeEnabled();
    // A future date is refused (error under the field, creation blocked) until it is corrected or emptied.
    await setup.lastDate('gasBoiler').fill(isoDaysAhead(3));
    await expect(setup.lastDateHint('gasBoiler')).toContainText('La date ne peut pas être dans le futur');
    await expect(setup.createTasks).toBeDisabled();
    await setup.lastDate('gasBoiler').fill(`${lastYear}-03-14`);
    await expect(setup.lastDateHint('gasBoiler')).toHaveCount(0);
    await expect(setup.createTasks).toBeEnabled();

    // Live preview: one line per selected device; the one without date reads « À renseigner » (no guessed due date), the dated one does not.
    await expect(setup.previewRows).toHaveCount(2);
    await expect(setup.preview.getByTestId('setup-preview-due').filter({ hasText: 'À renseigner' })).toHaveCount(1);

    await setup.createTasks.click();
    await expect(page).toHaveURL(/\/fr\/dashboard$/, { timeout: 15000 });
    await expect(page.getByTestId('toast')).toContainText(/2 entretiens créés/);

    // The house exists with its two devices.
    await page.goto(`/fr/houses/${houseId}`);
    await expect(page.getByRole('heading', { name: 'Maison des Lilas' })).toBeVisible({ timeout: 10000 });
  });

  test('P06 schedule shows a skeleton in place of each due date while the API computes them (#488)', async ({ page, request }) => {
    const user = await registerViaApi(request, { firstName: 'Sk', lastName: 'Eleton' });
    await addRefreshCookie(page.context(), user.refreshCookie);
    await page.goto('/fr/setup/house');

    const setup = new SetupPage(page);
    await setup.createHouse('Maison Squelette');
    await setup.chip('gasBoiler').click();
    const due = setup.previewRows.first().getByTestId('setup-preview-due');
    await expect(due).toHaveText('À renseigner');
    await expect(due).toHaveAttribute('data-loading', 'false');
    const settled = await due.boundingBox();

    let release!: () => void;
    const gate = new Promise<void>(resolve => { release = resolve; });
    await page.route('**/api/v1/maintenances/preview*', async route => { await gate; await route.continue(); });
    await setup.frequency('gasBoiler').selectOption('6');
    await expect(setup.preview).toHaveAttribute('aria-busy', 'true');
    await expect(setup.preview).toHaveAttribute('aria-live', 'polite');
    await expect(due).toHaveAttribute('data-loading', 'true');
    await expect(due.locator('.hf-skeleton')).toBeVisible();
    await expect(due).not.toContainText('À renseigner');
    const loading = await due.boundingBox();
    expect(loading!.height).toBe(settled!.height);
    await expect(setup.createTasks).toBeEnabled(); // creating is never blocked by the preview

    release();
    await expect(due).toHaveText('À renseigner');
    await expect(due.locator('.hf-skeleton')).toHaveCount(0);
    await expect(setup.preview).toHaveAttribute('aria-busy', 'false');
    const after = await due.boundingBox();
    expect(after!.height).toBe(settled!.height);
  });

  test('P06 creates the maintenance with the edited name and frequency', async ({ page, request }) => {
    const user = await registerViaApi(request, { firstName: 'Ed', lastName: 'It' });
    await addRefreshCookie(page.context(), user.refreshCookie);
    await page.goto('/fr/setup/house');

    const setup = new SetupPage(page);
    const houseId = await setup.createHouse('Maison du Test');
    await setup.chip('gasBoiler').click();

    // Required, 100 characters max; emptied, the name takes the catalogue default back on blur.
    const name = setup.taskName('gasBoiler');
    await expect(name).toHaveAttribute('maxlength', '100');
    await name.fill('');
    await name.blur();
    await expect(name).toHaveValue('Entretien annuel');

    await name.fill('Révision du brûleur');
    await setup.frequency('gasBoiler').selectOption('6');

    // The live schedule uses the edited name.
    await expect(setup.previewRows).toHaveCount(1);
    await expect(setup.previewRows.first()).toContainText('Révision du brûleur');
    // Its due date and status come from the API (POST /maintenances/preview): no date of the last intervention → « À renseigner ».
    await expect(setup.previewRows.first().getByTestId('setup-preview-due')).toHaveText('À renseigner');

    await setup.createTasks.click();
    await expect(page).toHaveURL(/\/fr\/dashboard$/, { timeout: 15000 });

    const headers = { Authorization: `Bearer ${user.token}` };
    const devices = (await (await request.get(`${API_URL}/api/v1/houses/${houseId}`, { headers })).json()).devices;
    expect(devices).toHaveLength(1);
    const types = (await (await request.get(`${API_URL}/api/v1/devices/${devices[0].id}`, { headers })).json()).maintenances;
    expect(types).toHaveLength(1);
    expect(types[0].name).toBe('Révision du brûleur');
    expect(types[0].intervalMonths).toBe(6);
    // Created without intervention: no due date, « to_fill » state.
    expect(types[0].nextDueDate ?? null).toBeNull();
    expect(types[0].status).toBe('to_fill');
  });

  test('"Passer" on P05 goes to the dashboard without creating a house', async ({ page }) => {
    const register = new RegisterPage(page);
    await register.goto();
    await page.waitForLoadState('networkidle');
    await register.register('Jean', 'Dupont', generateTestEmail(), PASSWORD);
    await register.expectRegisterSuccess();

    await new SetupPage(page).skip.click();
    await expect(page).toHaveURL(/\/fr\/dashboard$/, { timeout: 10000 });
  });

  test('"Passer" on P06 goes to the created house', async ({ page }) => {
    const register = new RegisterPage(page);
    await register.goto();
    await page.waitForLoadState('networkidle');
    await register.register('Jean', 'Dupont', generateTestEmail(), PASSWORD);
    await register.expectRegisterSuccess();

    const setup = new SetupPage(page);
    const houseId = await setup.createHouse();
    await setup.skip.click();
    await expect(page).toHaveURL(new RegExp(`/fr/houses/${houseId}$`), { timeout: 10000 });
  });

  test('P05 sends a user who already owns a house to the dashboard', async ({ page, request }) => {
    const owner = await registerViaApi(request, { firstName: 'Own', lastName: 'Er' });
    await createHouseViaApi(request, owner.token);
    await addRefreshCookie(page.context(), owner.refreshCookie);

    await page.goto('/fr/setup/house');
    await expect(page).toHaveURL(/\/fr\/dashboard$/, { timeout: 15000 });
  });

  test('Browser back button after registration does not return to register page', async ({ page }) => {
    const register = new RegisterPage(page);
    await register.goto();
    await page.waitForLoadState('networkidle');
    await register.register('Jean', 'Dupont', generateTestEmail(), PASSWORD);
    await register.expectRegisterSuccess();

    await page.goBack();
    await page.waitForLoadState('networkidle');

    // The /register entry was replaced; a signed-in user is never shown the form again (R6).
    expect(page.url()).not.toMatch(/\/register/);
  });

  test('User can login after registration', async ({ page }) => {
    const email = generateTestEmail();
    const register = new RegisterPage(page);
    await register.goto();
    await page.waitForLoadState('networkidle');
    await register.register('Test', 'User', email, PASSWORD);
    await register.expectRegisterSuccess();
    await new SetupPage(page).createHouse();

    // Simulate a closed browser: drop the refresh cookie; the in-memory token goes with the reload.
    await page.context().clearCookies();

    const login = new LoginPage(page);
    await login.goto();
    await login.login(email, PASSWORD);
    await expect(page).toHaveURL(/\/fr\/dashboard$/, { timeout: 10000 });
    await expect(page.getByText(/ma maison/i).first()).toBeVisible({ timeout: 10000 });
  });

  test('Duplicate email shows the message under the email field with a login link', async ({ page, request }) => {
    const existing = await registerViaApi(request, { firstName: 'Taken', lastName: 'User' });

    const register = new RegisterPage(page);
    await register.goto();
    await page.waitForLoadState('networkidle');
    await register.register('Another', 'User', existing.email, 'DifferentPass123!');

    await expect(register.emailError).toContainText('Un compte existe déjà avec cet email.');
    await expect(register.emailError.getByRole('link', { name: /se connecter/i })).toBeVisible();
    await expect(page).toHaveURL(/\/fr\/register/);
  });

  test('The password field stops at 72 characters and the email field at 255 (#538)', async ({ page }) => {
    const register = new RegisterPage(page);
    await register.goto();
    await page.waitForLoadState('networkidle');

    await expect(register.passwordInput).toHaveAttribute('maxlength', '72');
    await expect(register.emailInput).toHaveAttribute('maxlength', '255');
    await expect(page.locator('#password-hint')).toContainText('72');

    // Typing past the limit is blocked by the browser: only the first 72 characters are kept.
    await register.passwordInput.click();
    await register.passwordInput.pressSequentially('Aa1!' + 'a'.repeat(80), { delay: 5 });
    await expect(register.passwordInput).toHaveValue('Aa1!' + 'a'.repeat(68));
  });

  test('A password of 72 two-byte characters is refused before any API call, and kept (#538)', async ({ page }) => {
    let registerCalls = 0;
    page.on('request', (req) => {
      if (req.method() === 'POST' && req.url().includes('/auth/register')) registerCalls++;
    });

    const register = new RegisterPage(page);
    await register.goto();
    await page.waitForLoadState('networkidle');

    // 72 characters (the maxlength lets them in) but 140 bytes in UTF-8: BCrypt would only read 72.
    const password = 'Aa1!' + 'é'.repeat(68);
    await register.fillByPaste('Jean', 'Dupont', generateTestEmail(), password);
    await register.registerButton.click();

    const error = page.getByTestId('register-password-error');
    await expect(error).toContainText('Le mot de passe ne doit pas dépasser 72 caractères et 72 octets');
    await expect(register.passwordInput).toBeFocused();
    await expect(register.passwordInput).toHaveValue(password);
    await expect(page).toHaveURL(/\/fr\/register/);
    expect(registerCalls).toBe(0);
  });
});
