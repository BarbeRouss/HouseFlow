import { test as base, expect, Page } from '@playwright/test';
import { addRefreshCookie, registerViaApi } from '../fixtures/auth';

/**
 * #399 — public API documentation page: /{locale}/developers/api. Reachable without login, FR/EN, the narrative
 * sections render at once, the contract is downloadable. Linked from the public footer and from the P11 « Clés API »
 * section.
 * #557 (Scalar trial) — the operation reference is drawn by Scalar API Reference from the public contract
 * (/developers/houseflow-api.openapi.json, generated at build time from specs/openapi.yaml): self-hosted bundle, no
 * request leaves the site, native anchors (#tag/<tag>/<METHOD>/<path>).
 */
const doc = (page: Page) => page.getByTestId('api-docs');
const reference = (page: Page) => page.getByTestId('api-reference');
// Scalar draws an operation section lazily (when it is scrolled to or linked): the tag section is there as soon as
// the reference is mounted. Scalar prefixes the id of a section with its document slug (« api-1/tag/houses/POST/houses »).
const operation = (page: Page, method: string, tag: string, path: string) =>
  page.locator(`section[id$="tag/${tag}/${method}/${path}"]`);
const tagSection = (page: Page, tag: string) => page.locator(`section[id$="tag/${tag}"]`);

for (const [locale, title, auth] of [
  ['fr', 'API HouseFlow', "S'authentifier"],
  ['en', 'HouseFlow API', 'Authenticate'],
] as const) {
  base(`/${locale}/developers/api s'affiche sans connexion, avec l'authentification et la référence des opérations`, async ({ page }) => {
    await page.goto(`/${locale}/developers/api`);
    await expect(page.getByRole('heading', { level: 1, name: title }).first()).toBeVisible({ timeout: 30_000 });
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api$`)); // not redirected to the login

    await expect(page.getByRole('heading', { level: 2, name: auth })).toBeVisible();
    await expect(page.getByTestId('api-docs-curl-key')).toContainText('X-API-Key');
    await expect(page.getByTestId('api-docs-curl-key')).toContainText('YOUR_API_KEY');
    await expect(page.getByTestId('api-docs-curl-bearer')).toContainText('Authorization: Bearer');
    await expect(page.getByTestId('api-docs-base-url')).toHaveText(/^https:\/\/.+\/api\/v1$/, { timeout: 30_000 });

    // The reference is Scalar's: a public operation is there (GET /houses), an internal one is not (/admin/users).
    await expect(tagSection(page, 'houses').first()).toBeAttached({ timeout: 30_000 });
    await expect(page.getByTestId('api-docs-loading')).toHaveCount(0);
    await expect(page.getByTestId('api-docs-load-error')).toHaveCount(0);
    await expect(reference(page)).toContainText('/houses');
    expect(await reference(page).innerText()).not.toContain('/admin/users');

    const text = await doc(page).innerText();
    expect(text, 'a missing translation shows its key').not.toContain('apiDocs.');
    expect(text).toContain('rate_limited');
    await expect(page.getByTestId('api-docs-download')).toHaveAttribute('href', '/developers/houseflow-api.openapi.json');
    await expect(page.getByTestId('api-docs-settings-link')).toHaveAttribute('href', `/${locale}/settings#api`);
    if (locale === 'en') await expect(page.getByTestId('api-docs-french-note')).toBeVisible();
    else await expect(page.getByTestId('api-docs-french-note')).toHaveCount(0);
  });

  base(`/${locale}/developers/api ne fait aucune requête hors de l'origine du site`, async ({ page, baseURL }) => {
    // The site and its API (another origin in E2E, the same domain family in production); nothing else: no CDN, no
    // Scalar proxy (proxy.scalar.com), no registry, no font, no telemetry.
    const allowed = new Set([new URL(baseURL!).origin, new URL(process.env.API_URL || 'http://localhost:5203').origin]);
    const outside: string[] = [];
    page.on('request', (request) => {
      const url = new URL(request.url());
      if ((url.protocol === 'http:' || url.protocol === 'https:') && !allowed.has(url.origin)) outside.push(request.url());
    });

    await page.goto(`/${locale}/developers/api`);
    await expect(tagSection(page, 'houses').first()).toBeAttached({ timeout: 30_000 });
    // Open an operation and the search, the two interactions that could reach out.
    await reference(page).locator('a[href="#tag/houses/POST/houses"]').first().click();
    await expect(operation(page, 'POST', 'houses', 'houses')).toBeInViewport();
    await page.waitForTimeout(1_000);
    expect(outside, 'requests outside the site').toEqual([]);
  });
}

base("une ancre d'opération Scalar ouvre la page sur l'opération", async ({ page }) => {
  await page.goto('/en/developers/api#tag/houses/POST/houses');
  const post = operation(page, 'POST', 'houses', 'houses');
  await expect(post).toBeVisible({ timeout: 30_000 });
  await expect(post).toBeInViewport();
  await expect(page).toHaveURL(/\/en\/developers\/api#tag\/houses\/POST\/houses$/); // the router left the hash alone
  await expect(page.getByTestId('api-docs')).toBeAttached(); // still the page, not the home
});

base("un clic dans le menu de la référence change l'ancre, le bouton retour revient à la précédente", async ({ page }) => {
  await page.goto('/en/developers/api');
  const sidebar = reference(page);
  const get = sidebar.locator('a[href="#tag/houses/GET/houses"]').first();
  await expect(get).toBeVisible({ timeout: 30_000 });
  await get.click();
  await expect(page).toHaveURL(/#tag\/houses\/GET\/houses$/);
  await expect(operation(page, 'GET', 'houses', 'houses')).toBeInViewport();

  await sidebar.locator('a[href="#tag/houses/POST/houses"]').first().click();
  await expect(page).toHaveURL(/#tag\/houses\/POST\/houses$/);
  await expect(operation(page, 'POST', 'houses', 'houses')).toBeInViewport();

  await page.goBack();
  await expect(page).toHaveURL(/#tag\/houses\/GET\/houses$/);
  await expect(operation(page, 'GET', 'houses', 'houses')).toBeInViewport();
  await expect(page.getByTestId('api-docs')).toBeAttached(); // still the same page, not a reload to the home
});

base("si le contrat ne se charge pas, un message le dit et le reste de la page reste affiché", async ({ page }) => {
  await page.route('**/developers/houseflow-api.openapi.json', (route) => route.fulfill({ status: 404, body: 'not found' }));
  await page.goto('/en/developers/api');
  await expect(page.getByTestId('api-docs-load-error')).toBeVisible({ timeout: 30_000 });
  await expect(page.getByTestId('api-docs-loading')).toHaveCount(0);
  await expect(page.getByRole('heading', { level: 2, name: 'Authenticate' })).toBeVisible();
  await expect(page.getByTestId('api-docs-download')).toBeVisible();
  await expect(page.getByTestId('api-docs-base-url')).toHaveText('BASE_URL');
  await expect(operation(page, 'GET', 'houses', 'houses')).toHaveCount(0);
});

// #556 — <base href="/"> made every href="#x" resolve to "/#x": a click left the page. In-page links carry the page path.
for (const locale of ['fr', 'en'] as const) {
  base(`/${locale}/developers/api : un lien d'ancrage reste sur la page, défile jusqu'à la section et Précédent revient`, async ({ page }) => {
    await page.goto(`/${locale}/developers/api`);
    const toc = page.getByTestId('api-docs-toc');
    await expect(toc).toBeVisible({ timeout: 30_000 });
    await expect(tagSection(page, 'houses').first()).toBeAttached({ timeout: 30_000 }); // reference mounted
    // The narrative part of the page: Scalar's own hash links (#tag/...) live in the reference, outside this block.
    expect(await doc(page).locator('a[href^="#"]').count(), 'no bare fragment link').toBe(0);

    await toc.locator('a[href$="#limits"]').click();
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api#limits$`));
    await expect(page.getByTestId('api-docs')).toBeVisible();
    await expect(page.locator('#limits')).toBeInViewport();
    await expect(page.locator('#limits')).toBeFocused(); // keyboard continues from the section

    // The reference entry of the table of contents, outside the reading column.
    await toc.locator('a[href$="#reference"]').click();
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api#reference$`));
    await expect(page.getByTestId('api-docs')).toBeVisible();
    await expect(page.locator('#reference')).toBeInViewport();

    await page.goBack();
    await expect(page).toHaveURL(new RegExp(`/${locale}/developers/api#limits$`));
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
  expect(contract.paths['/admin/users']).toBeUndefined(); // administrator only: never a key
  expect(contract.paths['/houses']).toBeDefined();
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

for (const width of [320, 360]) {
  base(`la page et la référence ne débordent pas (${width} px)`, async ({ page }) => {
    await page.setViewportSize({ width, height: 740 });
    await page.goto('/en/developers/api');
    await expect(tagSection(page, 'houses').first()).toBeAttached({ timeout: 30_000 });
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    expect(overflow).toBeLessThanOrEqual(0);
  });
}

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
