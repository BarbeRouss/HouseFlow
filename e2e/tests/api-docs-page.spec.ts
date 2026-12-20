import { test as base, expect, Page } from '@playwright/test';
import { addRefreshCookie, registerViaApi } from '../fixtures/auth';

/**
 * #399 — public API documentation page: /{locale}/developers/api. Reachable without login, FR/EN,
 * the narrative sections render at once, the operation reference comes from the static file generated at
 * build time from specs/openapi.yaml (/developers/api-reference.json), the contract is downloadable.
 * Linked from the public footer and from the P11 « Clés API » section.
 */
const doc = (page: Page) => page.getByTestId('api-docs');

for (const [locale, title, auth] of [
  ['fr', 'API HouseFlow', "S'authentifier"],
  ['en', 'HouseFlow API', 'Authenticate'],
] as const) {
  base(`/${locale}/developers/api s'affiche sans connexion, avec l'authentification et des opérations ancrées`, async ({ page }) => {
    await page.goto(`/${locale}/developers/api`);
    await expect(page.getByRole('heading', { level: 1, name: title })).toBeVisible({ timeout: 30_000 });
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api$`)); // not redirected to the login

    await expect(page.getByRole('heading', { level: 2, name: auth })).toBeVisible();
    await expect(page.getByTestId('api-docs-curl-key')).toContainText('X-API-Key');
    await expect(page.getByTestId('api-docs-curl-key')).toContainText('YOUR_API_KEY');
    await expect(page.getByTestId('api-docs-curl-bearer')).toContainText('Authorization: Bearer');

    // Reference rendered from the generated static file: grouped by tag, one anchor per operation.
    const operations = page.getByTestId('api-operation');
    await expect(operations.first()).toBeVisible({ timeout: 30_000 });
    expect(await operations.count()).toBeGreaterThan(10);
    await expect(page.locator('#op-get-houses')).toBeVisible();
    await expect(page.getByTestId('api-docs-base-url')).toHaveText(/^https:\/\/.+\/api\/v1$/);
    await expect(page.getByTestId('api-docs-toc-tags').locator('a').first()).toBeVisible();

    const text = await doc(page).innerText();
    expect(text, 'a missing translation shows its key').not.toContain('apiDocs.');
    expect(text).toContain('200');
    expect(text).toContain('rate_limited');
    await expect(page.getByTestId('api-docs-download')).toHaveAttribute('href', '/developers/houseflow-api.openapi.json');
    await expect(page.getByTestId('api-docs-settings-link')).toHaveAttribute('href', `/${locale}/settings#api`);
    if (locale === 'en') await expect(page.getByTestId('api-docs-french-note')).toBeVisible();
    else await expect(page.getByTestId('api-docs-french-note')).toHaveCount(0);
  });
}

base("une ancre d'opération ouvre la page sur l'opération, une fois la référence chargée", async ({ page }) => {
  await page.goto('/en/developers/api#op-post-houses');
  const operation = page.locator('#op-post-houses');
  await expect(operation).toBeVisible({ timeout: 30_000 });
  await expect(operation).toBeInViewport();
  // Schemas are rendered when the block is opened.
  await operation.getByTestId('api-operation-body').locator('summary').click();
  await expect(operation.getByTestId('api-operation-body')).toContainText('name');
});

// #556 — <base href="/"> made every href="#x" resolve to "/#x": a click left the page. In-page links carry the page path.
for (const locale of ['fr', 'en'] as const) {
  base(`/${locale}/developers/api : un lien d'ancrage reste sur la page, défile jusqu'à la section et Précédent revient`, async ({ page }) => {
    await page.goto(`/${locale}/developers/api`);
    const toc = page.getByTestId('api-docs-toc');
    await expect(toc).toBeVisible({ timeout: 30_000 });
    await expect(page.getByTestId('api-operation').first()).toBeVisible({ timeout: 30_000 }); // reference loaded
    expect(await page.locator('a[href^="#"]').count(), 'no bare fragment link').toBe(0);

    await toc.locator('a[href$="#limits"]').click();
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api#limits$`));
    await expect(page.getByTestId('api-docs')).toBeVisible();
    await expect(page.locator('#limits')).toBeInViewport();
    await expect(page.locator('#limits')).toBeFocused(); // keyboard continues from the section

    // A tag of the reference, then the title of an operation.
    await page.getByTestId('api-docs-toc-tags').locator('a').nth(1).click();
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api#[^/]+$`));
    const tagAnchor = new URL(page.url()).hash.slice(1);
    await expect(page.locator(`[id="${tagAnchor}"]`)).toBeInViewport();

    const operation = page.locator('#op-get-houses');
    await operation.locator('h4 a').click();
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api#op-get-houses$`));
    await expect(page.getByTestId('api-docs')).toBeVisible();
    await expect(operation).toBeInViewport();

    await page.goBack();
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api#${tagAnchor}$`));
    await expect(page.getByTestId('api-docs')).toBeVisible();
  });
}

base('/fr/developers/api : le lien de la table des matières fonctionne à 320 px', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 640 });
  await page.goto('/fr/developers/api');
  const link = page.getByTestId('api-docs-toc').locator('a[href$="#errors"]');
  await expect(link).toBeVisible({ timeout: 30_000 });
  await link.click();
  await expect(page).toHaveURL(/\/fr\/developers\/api#errors$/);
  await expect(page.locator('#errors')).toBeInViewport();
});

base('le contrat OpenAPI téléchargeable est un document OpenAPI 3 limité aux opérations accessibles par clé', async ({ request }) => {
  const res = await request.get('/developers/houseflow-api.openapi.json');
  expect(res.status()).toBe(200);
  const contract = await res.json();
  expect(contract.openapi).toMatch(/^3\./);
  expect(Object.keys(contract.paths).length).toBeGreaterThan(0);
  expect(contract.servers).toHaveLength(1);
  expect(contract.servers[0].url).toMatch(/^https:\/\//);
  expect(Object.keys(contract.components.securitySchemes)).toEqual(['ApiKeyAuth']);
  expect(contract.paths['/auth/logout']).toBeUndefined(); // x-houseflow-public: false
  expect(contract.paths['/users/me']).toBeUndefined(); // JWT only
});

// #396 — the MCP documentation server: its address and a client configuration, copyable, FR/EN, no overflow on mobile.
for (const [locale, copied, distinction] of [
  ['fr', 'Copié', 'Connecter Claude à mes maisons'],
  ['en', 'Copied', 'Connect Claude to my houses'],
] as const) {
  base(`/${locale}/developers/api présente le serveur MCP de documentation, copiable, distinct de celui des maisons`, async ({ page }) => {
    await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
    await page.goto(`/${locale}/developers/api`);
    const mcp = page.getByTestId('api-docs-mcp');
    await expect(mcp).toBeVisible({ timeout: 30_000 });

    const url = page.getByTestId('api-docs-mcp-url');
    await expect(url).toHaveText(/^https?:\/\/.+\/mcp-docs$/);
    await expect(url).not.toContainText('/mcp/'); // a sibling of /mcp (the OAuth resource), not a sub-path
    await expect(page.getByTestId('api-docs-mcp-config')).toContainText('"url": "' + (await url.innerText()) + '"');
    await expect(page.getByTestId('api-docs-mcp-settings-link')).toHaveAttribute('href', `/${locale}/settings#applications`);
    await expect(page.getByTestId('api-docs-mcp-settings-link')).toHaveText(distinction);

    const copy = page.getByTestId('api-docs-mcp-url-copy');
    await copy.click();
    await expect(copy).toContainText(copied);
    expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(await url.innerText());

    const text = await page.getByTestId('api-docs').innerText();
    expect(text, 'a missing translation shows its key').not.toContain('apiDocs.mcp');
  });
}

base('le bloc MCP défile dans ses propres blocs sans élargir la page (mobile)', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await page.goto('/en/developers/api');
  await expect(page.getByTestId('api-docs-mcp-config')).toBeVisible({ timeout: 30_000 });
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(0);
  await expect(page.getByTestId('api-docs-mcp-url-copy')).toBeVisible();
});

base('la page défile dans ses propres blocs sans élargir la page (mobile)', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 });
  await page.goto('/en/developers/api');
  await expect(page.getByTestId('api-operation').first()).toBeVisible({ timeout: 30_000 });
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(0);
});

base('le pied de page public renvoie vers la documentation dans la langue courante', async ({ page }) => {
  await page.goto('/en/privacy');
  const link = page.getByTestId('footer-api-docs');
  await expect(link).toBeVisible({ timeout: 30_000 });
  await expect(link).toHaveAttribute('href', '/en/developers/api');
  await link.click();
  await expect(page).toHaveURL(/\/en\/developers\/api$/);
});

const test = base.extend<{ settings: Page }>({
  settings: async ({ page, request }, use) => {
    const user = await registerViaApi(request, { firstName: 'Doc', lastName: 'Api' });
    await addRefreshCookie(page.context(), user.refreshCookie);
    await use(page);
  },
});

test.describe('Lien depuis « Clés API »', () => {
  for (const locale of ['fr', 'en'] as const) {
    test(`la section des réglages renvoie vers la page dans la langue courante (${locale})`, async ({ settings: page }) => {
      await page.goto(`/${locale}/settings#api`);
      const link = page.getByTestId('api-keys-doc-link');
      await expect(link).toBeVisible({ timeout: 30_000 });
      await expect(link).toHaveAttribute('href', `/${locale}/developers/api`);
      await link.click();
      await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api$`));
      await expect(page.getByTestId('api-docs')).toBeVisible({ timeout: 30_000 }); // a signed-in user sees the same page
    });
  }
});
