import { test, expect } from '@playwright/test';

test('Page loads without errors', async ({ page }) => {
  // Listen for console errors
  const errors: string[] = [];
  page.on('console', msg => {
    // Without a session, the silent refresh the app attempts at boot gets an expected
    // 401 that Chromium reports as a console error; anything else is a real error.
    const expectedBootRefresh401 =
      msg.location().url.includes('/api/v1/auth/refresh') && /\b401\b/.test(msg.text());
    // The Debug dev server (dotnet run) lets the .NET Hot Reload client probe
    // /_framework/dotnet-browser-tools/hot-reload-settings.json; it does not exist
    // and the 404 is reported as a console error. Dev tooling, not an app error.
    const expectedHotReloadProbe404 =
      msg.location().url.includes('/_framework/dotnet-browser-tools/hot-reload-settings.json') &&
      /\b404\b/.test(msg.text());
    if (msg.type() === 'error' && !expectedBootRefresh401 && !expectedHotReloadProbe404) {
      errors.push(`${msg.text()} (${msg.location().url})`);
    }
  });

  // Listen for page errors
  page.on('pageerror', error => {
    errors.push(`Page error: ${error.message}`);
  });

  // Navigate to login page
  await page.goto('/fr/login');

  // Wait for page to load
  await page.waitForLoadState('networkidle');

  // Check for HouseFlow title
  const title = await page.title();
  console.log('Page title:', title);

  // P02: the logo line « HouseFlow » above the page h1 « Bon retour »
  const heading = await page.locator('h1').textContent();
  const brand = await page.locator('main').textContent();
  console.log('Heading:', heading);

  // Log all errors
  if (errors.length > 0) {
    console.log('Errors found:', errors);
  }

  // Assertions
  expect(title).toBe('HouseFlow');
  expect(heading).toContain('Bon retour');
  expect(brand).toContain('HouseFlow');
  expect(errors.length).toBe(0);
});

test('P02: the indigo panel shows from 1024 px and is hidden below', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto('/fr/login');
  await expect(page.getByTestId('login-panel')).toBeVisible();

  await page.setViewportSize({ width: 800, height: 800 });
  await expect(page.getByTestId('login-panel')).toBeHidden();
});
