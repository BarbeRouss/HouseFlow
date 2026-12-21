import { Page, Locator, expect } from '@playwright/test';

export class LoginPage {
  readonly page: Page;
  readonly emailInput: Locator;
  readonly passwordInput: Locator;
  readonly loginButton: Locator;
  readonly errorMessage: Locator;

  constructor(page: Page) {
    this.page = page;
    this.emailInput = page.getByPlaceholder('you@example.com');
    this.passwordInput = page.getByPlaceholder('••••••••');
    this.loginButton = page.getByRole('button', { name: /sign in|se connecter/i });
    this.errorMessage = page.getByTestId('login-error');
  }

  async goto() {
    await this.page.goto('/fr/login');
  }

  async login(email: string, password: string) {
    // Webkit requires pressSequentially to properly trigger React onChange events
    await this.emailInput.click();
    await this.emailInput.pressSequentially(email, { delay: 50 });
    await expect(this.emailInput).toHaveValue(email);

    await this.passwordInput.click();
    await this.passwordInput.pressSequentially(password, { delay: 50 });
    await expect(this.passwordInput).toHaveValue(password);

    await this.loginButton.click();
  }

  async expectLoginError() {
    await expect(this.errorMessage).toBeVisible();
  }
}
