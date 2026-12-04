import { test as base, expect, Page } from '@playwright/test';
import { addRefreshCookie, registerViaApi } from '../fixtures/auth';

/**
 * #401 — public page of the HouseFlow connector for Claude: /{locale}/developers/claude.
 * The URL is permanent (written in the Claude Connectors Directory listing). Reachable without login,
 * FR/EN, static (no API call), documents the 10 tools of the MCP server, linked from the P11
 * « Connecter Claude » block.
 */
const TOOLS = [
  'list_houses', 'get_house', 'list_devices', 'get_device', 'list_interventions', 'list_upcoming_tasks',
  'log_intervention', 'update_intervention', 'create_device', 'update_device',
];

const doc = (page: Page) => page.getByTestId('claude-doc');

for (const [locale, title, revoke] of [
  ['fr', 'Connecter HouseFlow à Claude', 'Révoquer'],
  ['en', 'Connect HouseFlow to Claude', 'Revoke'],
] as const) {
  base(`/${locale}/developers/claude s'affiche sans connexion avec les 10 outils et l'adresse du serveur`, async ({ page }) => {
    await page.goto(`/${locale}/developers/claude`);
    await expect(page.getByRole('heading', { level: 1, name: title })).toBeVisible({ timeout: 30_000 });
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/claude$`)); // not redirected to the login

    const text = await doc(page).innerText();
    for (const name of TOOLS) expect(text, name).toContain(name);
    await expect(page.getByTestId('claude-doc-tool')).toHaveCount(10);
    await expect(page.getByTestId('claude-doc-tools-read').getByTestId('claude-doc-tool')).toHaveCount(6);
    await expect(page.getByTestId('claude-doc-tools-write').getByTestId('claude-doc-tool')).toHaveCount(4);
    expect(text, 'a missing translation shows its key').not.toContain('claudeDoc.');

    await expect(page.getByTestId('claude-doc-url')).toHaveText(/^https?:\/\/.+\/mcp$/);
    await expect(page.getByTestId('claude-doc-steps').locator('li')).toHaveCount(3);
    await expect(page.getByTestId('claude-doc-examples').locator('li')).toHaveCount(4);
    await expect(doc(page)).toContainText('houses:read');
    await expect(doc(page)).toContainText('houses:write');
    await expect(doc(page)).toContainText(revoke);

    // Contact (LegalConstants) and privacy policy link.
    await expect(page.getByTestId('legal-contact')).toContainText('privacy@houseflow.cloud');
    await expect(doc(page).locator(`a[href="/${locale}/privacy"]`).first()).toBeVisible();
  });
}

base('le bloc URL défile dans son propre bloc sans élargir la page (mobile)', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await page.goto('/en/developers/claude');
  await expect(page.getByTestId('claude-doc-url')).toBeVisible({ timeout: 30_000 });
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(0);
});

const test = base.extend<{ settings: Page }>({
  settings: async ({ page, request }, use) => {
    const user = await registerViaApi(request, { firstName: 'Doc', lastName: 'Claude' });
    await addRefreshCookie(page.context(), user.refreshCookie);
    await use(page);
  },
});

test.describe('Lien depuis « Connecter Claude »', () => {
  for (const locale of ['fr', 'en'] as const) {
    test(`le bloc des réglages renvoie vers la page dans la langue courante (${locale})`, async ({ settings: page }) => {
      await page.goto(`/${locale}/settings#applications`);
      const link = page.getByTestId('connect-claude').getByTestId('connect-claude-doc-link');
      await expect(link).toBeVisible({ timeout: 30_000 });
      await expect(link).toHaveAttribute('href', `/${locale}/developers/claude`);
      await link.click();
      await expect(page).toHaveURL(new RegExp(`/${locale}/developers/claude$`));
      await expect(page.getByTestId('claude-doc')).toBeVisible({ timeout: 30_000 }); // a signed-in user sees the same page
    });
  }
});
