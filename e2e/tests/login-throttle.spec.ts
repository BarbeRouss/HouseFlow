import { test, expect } from '@playwright/test';
import { loginViaApi, registerViaApi } from '../fixtures/auth';
import { LoginPage } from '../pages/login-page';

/**
 * Per-account login throttle (#539): 5 consecutive failures on an e-mail lock it for a while. The page
 * says how long to wait (never whether the account exists), keeps the typed password and stays usable.
 * (The per-IP rate limiter is off outside Azure, so it does not get in the way here.)
 */
test.describe('Login throttle (per account)', () => {
  test('After 5 failures the login page shows the wait message and keeps the password', async ({ page, request }) => {
    const password = 'TestPassword123!';
    const user = await registerViaApi(request, { firstName: 'Trop', lastName: 'Essais', password });

    for (let attempt = 1; attempt <= 5; attempt++) {
      const res = await loginViaApi(request, { email: user.email, password: 'WrongPassword1!' });
      expect(res.status(), `failed attempt ${attempt}`).toBe(401);
    }

    // The right password is refused too while the lock-out lasts.
    const login = new LoginPage(page);
    await login.goto();
    await login.login(user.email, password);

    const error = login.errorMessage;
    await expect(error).toBeVisible();
    await expect(error).toHaveAttribute('data-code', 'login_throttled');
    await expect(error).toContainText('Trop de tentatives. Réessayez dans 1 minute.');
    await expect(login.passwordInput).toHaveValue(password);
    await expect(page).toHaveURL(/\/fr\/login/);

    // The form stays usable: a new attempt before the end gets the same message.
    await login.loginButton.click();
    await expect(error).toContainText('Trop de tentatives. Réessayez dans 1 minute.');
    await expect(login.loginButton).toBeEnabled();
  });
});
