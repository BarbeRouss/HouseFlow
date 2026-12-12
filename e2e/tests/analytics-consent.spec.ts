import { test, expect, Page } from '@playwright/test';
import { createHouse, openAs, registerUser } from '../fixtures/maintenance-seed';

/**
 * Product analytics (#439): PostHog only after consent, and only where a key is configured.
 *
 * The test environments carry no PostHog key, so by default there is no banner and no request to PostHog.
 * The "key configured" cases inject a fake key into the runtime config (appsettings.json) and answer every
 * PostHog address with a local stub: PostHog is NEVER contacted from the tests.
 */

const FAKE_KEY = 'phc_e2eFakeKey123';
const POSTHOG = /posthog\.com/;
const CONSENT_KEY = 'hf-analytics-consent';

/** Records every request to PostHog; answers them locally (the real service is never reached). */
async function stubPostHog(page: Page): Promise<string[]> {
  const requests: string[] = [];
  await page.route(POSTHOG, async (route) => {
    requests.push(route.request().url());
    // Stand-in for array.js: leaves what the official snippet queued in `posthog._i` for the tests to read.
    await route.fulfill({
      contentType: 'application/javascript',
      body: 'window.__phLoaded = true;',
    });
  });
  return requests;
}

/** Serves the runtime config with a PostHog key, as the production deployment does. */
async function withKey(page: Page) {
  await page.route('**/appsettings.json', async (route) => {
    const response = await route.fetch();
    const config = await response.json();
    await route.fulfill({ response, json: { ...config, PostHogKey: FAKE_KEY } });
  });
}

test.describe('Sans clé PostHog (tous les environnements hors production)', () => {
  test('aucun bandeau, aucun lien « Gérer mes cookies », aucune requête vers PostHog', async ({ page }) => {
    const requests: string[] = [];
    page.on('request', (r) => { if (POSTHOG.test(r.url())) requests.push(r.url()); });

    await page.goto('/fr/login');
    await page.waitForLoadState('networkidle');
    await page.goto('/fr/privacy');
    await page.waitForLoadState('networkidle');

    await expect(page.getByTestId('cookie-banner')).toHaveCount(0);
    await expect(page.getByTestId('footer-cookies')).toHaveCount(0);
    expect(await page.evaluate(() => document.querySelectorAll('script[src*="posthog"]').length)).toBe(0);
    expect(requests).toEqual([]);
  });

  test('une clé mal formée est ignorée : aucun bandeau', async ({ page }) => {
    await page.route('**/appsettings.json', async (route) => {
      const response = await route.fetch();
      const config = await response.json();
      await route.fulfill({ response, json: { ...config, PostHogKey: 'pas-une-cle' } });
    });

    await page.goto('/fr/login');
    await page.waitForLoadState('networkidle');

    await expect(page.getByTestId('cookie-banner')).toHaveCount(0);
  });
});

test.describe('Avec une clé PostHog (production)', () => {
  test('le bandeau s\'affiche avant tout choix, sans script ni requête PostHog', async ({ page }) => {
    const requests = await stubPostHog(page);
    await withKey(page);

    await page.goto('/fr/login');

    const banner = page.getByTestId('cookie-banner');
    await expect(banner).toBeVisible();
    await expect(page.getByTestId('cookie-accept')).toBeVisible();
    await expect(page.getByTestId('cookie-refuse')).toBeVisible();
    // Même niveau : même taille, même classe de bouton (refuser aussi simple qu'accepter).
    const accept = await page.getByTestId('cookie-accept').boundingBox();
    const refuse = await page.getByTestId('cookie-refuse').boundingBox();
    expect(Math.abs(accept!.height - refuse!.height)).toBeLessThan(1);
    expect(Math.abs(accept!.width - refuse!.width)).toBeLessThan(40);
    expect(await page.getByTestId('cookie-accept').getAttribute('class'))
      .toBe(await page.getByTestId('cookie-refuse').getAttribute('class'));

    await page.waitForLoadState('networkidle');
    expect(requests).toEqual([]);
    expect(await page.evaluate(() => document.querySelectorAll('script[src*="posthog"]').length)).toBe(0);
    expect(await page.evaluate((k) => localStorage.getItem(k), CONSENT_KEY)).toBeNull();
    // L'app reste utilisable : le formulaire de connexion n'est pas bloqué.
    await expect(page.locator('input[type="password"]')).toBeEnabled();
  });

  test('« Refuser » : rien n\'est chargé, le refus est mémorisé et le bandeau ne revient pas', async ({ page }) => {
    const requests = await stubPostHog(page);
    await withKey(page);

    await page.goto('/fr/login');
    await page.getByTestId('cookie-refuse').click();

    await expect(page.getByTestId('cookie-banner')).toHaveCount(0);
    const stored = JSON.parse((await page.evaluate((k) => localStorage.getItem(k), CONSENT_KEY))!);
    expect(stored.choice).toBe('refused');
    expect(Object.keys(stored).sort()).toEqual(['at', 'choice']);

    await page.goto('/fr/register');
    await page.waitForLoadState('networkidle');
    await expect(page.getByTestId('cookie-banner')).toHaveCount(0);
    expect(requests).toEqual([]);
    expect(await page.evaluate(() => document.querySelectorAll('script[src*="posthog"]').length)).toBe(0);
  });

  test('« Accepter » : PostHog est initialisé, textes et champs masqués, sessions anonymes', async ({ page }) => {
    const requests = await stubPostHog(page);
    await withKey(page);

    await page.goto('/fr/login');
    await page.getByTestId('cookie-accept').click();
    await expect(page.getByTestId('cookie-banner')).toHaveCount(0);

    await expect.poll(() => requests.length).toBeGreaterThan(0);
    expect(requests.every((u) => u.startsWith('https://eu-assets.i.posthog.com/'))).toBe(true);

    const init = await page.evaluate(() => {
      const [key, config] = (window as any).posthog._i[0];
      return {
        key,
        apiHost: config.api_host,
        personProfiles: config.person_profiles,
        maskAllText: config.mask_all_text,
        maskAllElementAttributes: config.mask_all_element_attributes,
        maskAllInputs: config.session_recording.maskAllInputs,
        maskTextSelector: config.session_recording.maskTextSelector,
        recordBody: config.session_recording.recordBody,
        recordHeaders: config.session_recording.recordHeaders,
        pageview: config.capture_pageview,
        autocapture: config.autocapture,
        beforeSend: typeof config.before_send,
        // Calls that would identify the visitor: there must be none.
        identify: (window as any).posthog.filter((c: any[]) => c[0] === 'identify').length,
      };
    });
    expect(init).toEqual({
      key: FAKE_KEY,
      apiHost: 'https://eu.i.posthog.com',
      personProfiles: 'never',
      maskAllText: true,
      maskAllElementAttributes: true,
      maskAllInputs: true,
      maskTextSelector: '*',
      recordBody: false,
      recordHeaders: false,
      pageview: 'history_change',
      autocapture: true,
      beforeSend: 'function',
      identify: 0,
    });
    const stored = JSON.parse((await page.evaluate((k) => localStorage.getItem(k), CONSENT_KEY))!);
    expect(stored.choice).toBe('accepted');
  });

  test('before_send : seuls les paramètres utm_* sont conservés, filtrés (@, longueur), identifiants de clic retirés (#449)', async ({ page }) => {
    const requests = await stubPostHog(page);
    await withKey(page);
    await page.goto('/fr/login');
    await page.getByTestId('cookie-accept').click();
    await expect.poll(() => requests.length).toBeGreaterThan(0);

    const out = await page.evaluate(() => {
      const beforeSend = (window as any).posthog._i[0][1].before_send;
      const send = (properties: Record<string, any>) => beforeSend({ event: 'x', properties }).properties;
      const long = 'a'.repeat(300);
      return {
        withUtmAndToken: send({ $current_url: 'https://x/fr/login?utm_source=news&token=abc#frag' }).$current_url,
        withoutUtm: send({ $current_url: 'https://x/fr/login?token=abc&code=1#frag' }).$current_url,
        emailInUrl: send({ $current_url: 'https://x/fr/login?utm_campaign=a%40b.fr&utm_medium=email' }).$current_url,
        longValue: new URL(send({ $current_url: `https://x/fr/login?utm_term=${long}` }).$current_url).searchParams.get('utm_term')!.length,
        invitation: send({ $current_url: 'https://x/fr/invitations/secret?utm_source=x&token=y', $pathname: '/fr/invitations/secret' }),
        props: send({
          utm_source: 'a@b.fr',
          $initial_utm_source: 'a@b.fr',
          $session_entry_utm_source: 'a@b.fr',
          utm_medium: 'email',
          utm_content: long,
          gclid: 'x',
          $initial_fbclid: 'y',
        }),
      };
    });

    expect(out.withUtmAndToken).toBe('https://x/fr/login?utm_source=news');
    expect(out.withoutUtm).toBe('https://x/fr/login');
    expect(out.emailInUrl).toBe('https://x/fr/login?utm_medium=email');
    expect(out.longValue).toBe(100);
    expect(out.invitation.$current_url).toBe('https://x/fr/invitations/:token?utm_source=x');
    expect(out.invitation.$pathname).toBe('/fr/invitations/:token');
    expect(out.props.utm_source).toBeUndefined();
    expect(out.props.$initial_utm_source).toBeUndefined();
    expect(out.props.$session_entry_utm_source).toBeUndefined();
    expect(out.props.utm_medium).toBe('email');
    expect(out.props.utm_content).toHaveLength(100);
    expect(out.props.gclid).toBeUndefined();
    expect(out.props.$initial_fbclid).toBeUndefined();
  });

  test('l\'acceptation mémorisée relance PostHog au rechargement, sans bandeau', async ({ page }) => {
    const requests = await stubPostHog(page);
    await withKey(page);
    await page.goto('/fr/login');
    await page.getByTestId('cookie-accept').click();
    await expect.poll(() => requests.length).toBeGreaterThan(0);

    requests.length = 0;
    await page.reload();

    await expect(page.locator('input[type="password"]')).toBeVisible();
    await expect(page.getByTestId('cookie-banner')).toHaveCount(0);
    await expect.poll(() => requests.length).toBeGreaterThan(0);
  });

  test('un choix de plus de 6 mois est redemandé', async ({ page }) => {
    const requests = await stubPostHog(page);
    await withKey(page);
    const old = new Date(Date.now() - 200 * 24 * 3600 * 1000).toISOString();
    await page.addInitScript(([k, at]) => {
      localStorage.setItem(k, JSON.stringify({ choice: 'accepted', at }));
    }, [CONSENT_KEY, old]);

    await page.goto('/fr/login');

    await expect(page.getByTestId('cookie-banner')).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(requests).toEqual([]);
  });

  test('« Gérer mes cookies » rouvre le bandeau ; refuser arrête PostHog aussitôt', async ({ page }) => {
    const requests = await stubPostHog(page);
    await withKey(page);
    await page.goto('/fr/login');
    await page.getByTestId('cookie-accept').click();
    await expect.poll(() => requests.length).toBeGreaterThan(0);
    await expect(page.getByTestId('cookie-banner')).toHaveCount(0);

    await page.getByTestId('footer-cookies').click();
    await expect(page.getByTestId('cookie-banner')).toBeVisible();
    await page.getByTestId('cookie-refuse').click();

    await expect(page.getByTestId('cookie-banner')).toHaveCount(0);
    await expect.poll(() =>
      page.evaluate(() => (window as any).posthog.filter((c: any[]) => c[0] === 'opt_out_capturing').length)
    ).toBe(1);
    const stored = JSON.parse((await page.evaluate((k) => localStorage.getItem(k), CONSENT_KEY))!);
    expect(stored.choice).toBe('refused');

    // Après rechargement : refus mémorisé, PostHog n'est plus chargé.
    requests.length = 0;
    await page.reload();
    await expect(page.locator('input[type="password"]')).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(requests).toEqual([]);
  });

  test('sur mobile, le bandeau ne recouvre pas la fin de la page', async ({ page }) => {
    await stubPostHog(page);
    await withKey(page);
    await page.setViewportSize({ width: 375, height: 667 });

    await page.goto('/fr/privacy');
    const banner = page.getByTestId('cookie-banner');
    await expect(banner).toBeVisible();
    const box = (await banner.boundingBox())!;
    expect(box.x).toBeGreaterThanOrEqual(0);
    expect(box.x + box.width).toBeLessThanOrEqual(375 + 1);

    // En bas de page, le dernier lien du pied de page est visible : ce que le bandeau recouvre ne contient que du vide.
    await page.evaluate(() => window.scrollTo(0, document.body.scrollHeight));
    const link = page.getByTestId('footer-cookies');
    await expect(link).toBeVisible();
    const covered = await link.evaluate((el) => {
      const r = el.getBoundingClientRect();
      const hit = document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2);
      return !(hit === el || el.contains(hit));
    });
    expect(covered).toBe(false);
  });

  test('sur mobile, connecté, le bandeau est au-dessus de la tab bar et ne la recouvre pas', async ({ page, request }) => {
    await stubPostHog(page);
    await withKey(page);
    await page.setViewportSize({ width: 375, height: 667 });
    const s = await registerUser(request, 'Cookie', 'Banner');
    await createHouse(request, s, 'Maison bandeau');

    await openAs(page, s, '/fr/dashboard');
    const banner = page.getByTestId('cookie-banner');
    const tabBar = page.locator('[data-hf-tabbar]');
    await expect(banner).toBeVisible({ timeout: 15000 });
    await expect(tabBar).toBeVisible();

    const b = (await banner.boundingBox())!;
    const t = (await tabBar.boundingBox())!;
    // Le bas du bandeau touche le haut de la tab bar (1 px de tolérance d'arrondi), sans chevauchement.
    expect(b.y + b.height).toBeLessThanOrEqual(t.y + 1);

    // Les onglets restent atteignables : le point au centre de chaque lien de la tab bar tombe sur la tab bar.
    const reachable = await tabBar.evaluate((nav) => Array.from(nav.querySelectorAll('a')).map((a) => {
      const r = a.getBoundingClientRect();
      const hit = document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2);
      return a === hit || a.contains(hit);
    }));
    expect(reachable.length).toBeGreaterThan(0);
    expect(reachable.every(Boolean)).toBe(true);
  });
});
