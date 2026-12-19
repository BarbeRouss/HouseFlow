import { test as base, expect, Page, APIRequestContext } from '@playwright/test';
import { addRefreshCookie, createHouseViaApi, createInvitationViaApi, registerViaApi } from '../fixtures/auth';
import { createDevice, createType, isoDaysAgo, logRecord, monthsAgo } from '../fixtures/maintenance-seed';

const FRONTEND_URL = process.env.FRONTEND_URL || 'http://localhost:3000';
const API_URL = process.env.API_URL || `http://localhost:${process.env.API_PORT || 5203}`;

function uniqueEmail(): string {
  return `test-${Date.now()}-${Math.random().toString(36).substring(7)}@houseflow.test`;
}

type Session = { token: string; refreshCookie: string };

/**
 * Register a user via API and return the access token, the refresh cookie
 * (to log the browser in) and the id of a house created for them (registration
 * creates no house any more: P05 does, here the API).
 */
async function registerUser(
  request: APIRequestContext,
  firstName: string,
  lastName: string
): Promise<Session & { houseId: string }> {
  const user = await registerViaApi(request, { firstName, lastName, email: uniqueEmail() });
  const houseId = await createHouseViaApi(request, user.token);
  return { token: user.token, refreshCookie: user.refreshCookie, houseId };
}

/**
 * Invite a new user (invitee email + role) who registers with the invitation token:
 * the API accepts it automatically (P03 invitation mode). Return the new user's session.
 */
async function inviteAndAccept(
  request: APIRequestContext,
  ownerToken: string,
  houseId: string,
  role: 'CollaboratorRW' | 'CollaboratorRO' | 'Tenant'
): Promise<Session> {
  const invitation = await createInvitationViaApi(request, ownerToken, houseId, role, uniqueEmail());
  const member = await registerViaApi(
    request,
    { firstName: `${role}First`, lastName: `${role}Last`, email: invitation.email },
    invitation.token,
  );
  expect(member.joinedHouseId).toBe(houseId);
  return { token: member.token, refreshCookie: member.refreshCookie };
}

/**
 * Login to the frontend with the user's refresh cookie: the app exchanges it
 * for an access token at boot (the token itself is never stored in the browser).
 */
async function loginWithSession(page: Page, session: Session, houseId: string) {
  await addRefreshCookie(page.context(), session.refreshCookie);

  // Navigate to the shared house
  await page.goto(`${FRONTEND_URL}/fr/houses/${houseId}`);
  await page.waitForLoadState('networkidle');
}

// Use base test (no fixture) since we manage auth ourselves
const test = base;

test.describe('RBAC UI Validation', () => {
  let owner: Session;
  let ownerToken: string;
  let houseId: string;
  let collabRW: Session;
  let collabRO: Session;
  let tenant: Session;
  let deviceId: string;

  test.beforeAll(async ({ request }) => {
    // Setup: Owner with house, device, and 3 invited roles
    owner = await registerUser(request, 'Owner', 'Boss');
    ownerToken = owner.token;
    houseId = owner.houseId;

    // Create a device via API
    const deviceRes = await request.post(`${API_URL}/api/v1/houses/${houseId}/devices`, {
      headers: { Authorization: `Bearer ${ownerToken}` },
      data: { name: 'Chaudière RBAC', type: 'Chaudière Gaz' },
    });
    const device = await deviceRes.json();
    deviceId = device.id;

    // Invite all roles
    collabRW = await inviteAndAccept(request, ownerToken, houseId, 'CollaboratorRW');
    collabRO = await inviteAndAccept(request, ownerToken, houseId, 'CollaboratorRO');
    tenant = await inviteAndAccept(request, ownerToken, houseId, 'Tenant');
  });

  // ====================================================================
  // Owner: ⋯ menu (edit / members / delete), members modal (M5), add devices
  // ====================================================================

  test('Owner sees the house menu, the members modal and « Ajouter un appareil »', async ({ page }) => {
    await loginWithSession(page, owner, houseId);

    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 10000 });
    await expect(page.getByTestId('add-device')).toBeVisible();
    await expect(page.getByTestId('members-avatars')).toBeVisible();

    await page.getByTestId('house-menu').click();
    await expect(page.getByTestId('house-menu-edit')).toBeVisible();
    await expect(page.getByTestId('house-menu-delete')).toBeVisible();
    await page.getByTestId('house-menu-members').click();

    // M5: owner first (no action) + the 3 invited members with a role selector and ✕.
    const modal = page.getByTestId('members-modal');
    await expect(modal).toBeVisible();
    const rows = modal.getByTestId('member-row');
    await expect(rows).toHaveCount(4);
    await expect(rows.first()).toHaveAttribute('data-role', 'Owner');
    await expect(rows.first()).toContainText(/\(vous\)/);
    await expect(rows.first().getByTestId('member-role')).toHaveCount(0);
    await expect(modal.getByTestId('member-role')).toHaveCount(3);
    await expect(modal.getByTestId('member-menu')).toHaveCount(3); // ⋯ → « Retirer »

    // Invite form: email + role (Collaborateur by default) + its description.
    await expect(modal.getByTestId('invite-email')).toBeVisible();
    await expect(modal.getByTestId('invite-role')).toHaveValue('CollaboratorRW');
    await expect(modal.getByTestId('invite-role-description')).toHaveText(/ajouter des appareils/i);
  });

  // ====================================================================
  // CollaboratorRW: can add devices and invite a tenant; no house edit/delete, no member management
  // ====================================================================

  test('CollaboratorRW sees « Ajouter un appareil » and a ⋯ menu limited to « Membres »', async ({ page }) => {
    await loginWithSession(page, collabRW, houseId);

    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 10000 });
    await expect(page.getByTestId('add-device')).toBeVisible();
    // P09 (specs/ux): no « Partagée · {rôle} » line any more; the members are named next to the avatars.
    await expect(page.getByTestId('house-members-names')).toBeVisible();
    await expect(page.getByTestId('members-avatars')).toBeVisible();

    // R5: hidden, never disabled.
    await page.getByTestId('house-menu').click();
    await expect(page.getByTestId('house-menu-members')).toBeVisible();
    await expect(page.getByTestId('house-menu-edit')).toHaveCount(0);
    await expect(page.getByTestId('house-menu-delete')).toHaveCount(0);
  });

  test('CollaboratorRW invites a tenant from M5 in restricted mode', async ({ page }) => {
    await loginWithSession(page, collabRW, houseId);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 10000 });
    await page.getByTestId('members-avatars').click();

    // Members read-only: roles as text, no selector, no ✕.
    const modal = page.getByTestId('members-modal');
    await expect(modal).toBeVisible();
    await expect(modal.getByTestId('member-row')).toHaveCount(4);
    await expect(modal.getByTestId('member-role')).toHaveCount(0);
    await expect(modal.getByTestId('member-menu')).toHaveCount(0);
    await expect(modal.getByTestId('member-role-label')).toHaveCount(3);

    // Invite form: role fixed to Locataire.
    await expect(modal.getByTestId('invite-role')).toHaveCount(0);
    await expect(modal.getByTestId('invite-role-fixed')).toHaveText(/locataire/i);

    const email = uniqueEmail();
    await modal.getByTestId('invite-email').fill(email);
    await modal.getByTestId('invite-submit').click();
    const link = modal.getByTestId('invitation-link');
    await expect(link).toHaveValue(/\/fr\/invitations\/[A-Za-z0-9_-]+$/);
    const firstLink = await link.inputValue();

    const row = modal.getByTestId('invitation-row').filter({ hasText: email });
    await expect(row).toContainText(/locataire/i);

    // Re-send and cancel stay available for tenant invitations.
    await row.getByTestId('invitation-resend').click();
    await expect(link).not.toHaveValue(firstLink);
    await row.getByTestId('invitation-menu').click();
    await page.getByTestId('invitation-cancel').click();
    await expect(modal.getByTestId('invitation-row').filter({ hasText: email })).toHaveCount(0);
  });

  // ====================================================================
  // CollaboratorRO: read-only, no add device, no menu
  // ====================================================================

  test('CollaboratorRO cannot see add device or edit controls', async ({ page }) => {
    await loginWithSession(page, collabRO, houseId);

    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 10000 });
    await expect(page.getByTestId('device-row')).toHaveCount(1);
    await expect(page.getByTestId('add-device')).toHaveCount(0);
    await expect(page.getByTestId('house-menu')).toHaveCount(0);
  });

  // ====================================================================
  // Tenant: read-only view, no device management
  // ====================================================================

  test('Tenant cannot see add device or house management controls', async ({ page }) => {
    await loginWithSession(page, tenant, houseId);

    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 10000 });
    await expect(page.getByTestId('add-device')).toHaveCount(0);
    await expect(page.getByTestId('house-menu')).toHaveCount(0);
    await expect(page.getByTestId('members-avatars')).toHaveCount(0);
  });

  test('P06 is not offered to members who cannot add devices (tenant, read-only) → P09', async ({ page, browser }) => {
    // m8: the setup form would only end in a 403 on « Créer » — the page sends them to the house.
    for (const member of [tenant, collabRO]) {
      const context = await browser.newContext();
      const memberPage = await context.newPage();
      await addRefreshCookie(context, member.refreshCookie);
      await memberPage.goto(`${FRONTEND_URL}/fr/setup/devices?house=${houseId}`);
      await expect(memberPage).toHaveURL(new RegExp(`/fr/houses/${houseId}$`), { timeout: 15000 });
      await expect(memberPage.getByTestId('device-row')).toHaveCount(1);
      await context.close();
    }
    // The owner still gets the form.
    await addRefreshCookie(page.context(), owner.refreshCookie);
    await page.goto(`${FRONTEND_URL}/fr/setup/devices?house=${houseId}`);
    await expect(page.getByTestId('setup-skip')).toBeVisible({ timeout: 15000 });
  });

  // ====================================================================
  // P08: a house shared with me shows the « Partagée » badge on its card (decision 19)
  // ====================================================================

  test('CollaboratorRW sees the shared house with the « Partagée » badge on P08', async ({ page }) => {
    await loginWithSession(page, collabRW, houseId);
    await page.goto(`${FRONTEND_URL}/fr/houses`);

    const card = page.locator(`[data-testid="house-card"][data-house-id="${houseId}"]`);
    await expect(card.getByTestId('house-shared')).toHaveText('Partagée', { timeout: 10000 });
    await expect(card.getByTestId('house-card-subtitle')).toHaveText(/1 appareil$/);
  });

  test('Owner of a shared house sees no « Partagée » badge on P08', async ({ page }) => {
    await loginWithSession(page, owner, houseId);
    await page.goto(`${FRONTEND_URL}/fr/houses`);

    const card = page.locator(`[data-testid="house-card"][data-house-id="${houseId}"]`);
    await expect(card).toBeVisible({ timeout: 10000 });
    await expect(card.getByTestId('house-shared')).toHaveCount(0);
  });
});

// ====================================================================
// M5: the owner sets a tenant's rights (« Enregistrer une intervention », « Voir les coûts »)
// ====================================================================

test.describe('Tenant rights (M5, owner only)', () => {
  test('Owner toggles a tenant’s logging and cost rights; the tenant’s pages follow', async ({ page, browser, request }) => {
    const owner = await registerUser(request, 'Owner', 'Rights');
    const deviceId = await createDevice(request, owner, owner.houseId, { name: 'Chaudière droits', type: 'Chaudière Gaz' });
    const typeId = await createType(request, owner, deviceId, { name: 'Entretien annuel', lastInterventionDate: monthsAgo(13) });
    await logRecord(request, owner, typeId, { date: isoDaysAgo(400), provider: 'Chauffage Martin', cost: 120 });
    const tenant = await inviteAndAccept(request, owner.token, owner.houseId, 'Tenant');

    const tenantContext = await browser.newContext();
    const tenantPage = await tenantContext.newPage();
    await addRefreshCookie(tenantContext, tenant.refreshCookie);
    const openTenantDevice = async () => {
      await tenantPage.goto(`${FRONTEND_URL}/fr/devices/${deviceId}`);
      await expect(tenantPage.getByRole('heading', { level: 1, name: 'Chaudière droits' })).toBeVisible({ timeout: 15000 });
      await expect(tenantPage.getByTestId('history-row').first()).toBeVisible();
    };

    // Defaults: a tenant may log maintenance but sees neither costs nor providers — not even an
    // empty « Prestataire » column (m1): the history keeps date · entretien only.
    await openTenantDevice();
    await expect(tenantPage.getByTestId('add-intervention').first()).toBeVisible();
    await expect(tenantPage.getByText('Chauffage Martin')).toHaveCount(0);
    await expect(tenantPage.getByText('120 €')).toHaveCount(0);
    await expect(tenantPage.getByTestId('history').getByText('Prestataire', { exact: true })).toHaveCount(0);
    await expect(tenantPage.getByTestId('history-provider')).toHaveCount(0);

    // Owner: M5 shows the rights under the tenant row only.
    await loginWithSession(page, owner, owner.houseId);
    await page.getByTestId('members-avatars').click();
    const modal = page.getByTestId('members-modal');
    await expect(modal.getByTestId('member-permissions')).toHaveCount(1);
    const tenantRow = modal.locator('[data-testid="member-row"][data-role="Tenant"]');
    const canLog = tenantRow.getByTestId('member-can-log');
    const canViewCosts = tenantRow.getByTestId('member-can-view-costs');
    await expect(canLog).toBeChecked();
    await expect(canViewCosts).not.toBeChecked();

    const saved = async (action: () => Promise<void>) => {
      const put = page.waitForResponse((r) => r.url().includes('/permissions') && r.request().method() === 'PUT');
      await action();
      expect((await put).ok()).toBeTruthy();
    };
    await saved(() => canLog.uncheck());
    await expect(page.getByText('Modifications enregistrées').first()).toBeVisible();
    await saved(() => canViewCosts.check());
    await expect(canLog).not.toBeChecked();
    await expect(canViewCosts).toBeChecked();

    // Tenant: « Ajouter une intervention » gone (hidden, not disabled — R5), costs and provider shown.
    await openTenantDevice();
    await expect(tenantPage.getByTestId('add-intervention')).toHaveCount(0);
    // The createType seed (monthsAgo(13)) and the 400-day-old record sort in a calendar-dependent order:
    // target the logged record by its provider rather than by position.
    const loggedRow = tenantPage.getByTestId('history-row').filter({ hasText: 'Chauffage Martin' });
    await expect(loggedRow).toContainText('120 €');
    await expect(tenantPage.getByTestId('history').getByText('Prestataire', { exact: true })).toBeVisible();

    // Owner hides the costs again → the tenant loses cost and provider.
    await saved(() => canViewCosts.uncheck());
    await expect(canViewCosts).not.toBeChecked();
    await openTenantDevice();
    await expect(tenantPage.getByText('Chauffage Martin')).toHaveCount(0);
    await expect(tenantPage.getByText('120 €')).toHaveCount(0);

    // The rights persist (reopening M5 reads them back from the API).
    await page.reload();
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
    await page.getByTestId('members-avatars').click();
    await expect(modal.locator('[data-testid="member-row"][data-role="Tenant"]').getByTestId('member-can-log')).not.toBeChecked();
    await tenantContext.close();
  });

  test('RW collaborator (restricted mode) does not see the tenant rights', async ({ page, request }) => {
    const owner = await registerUser(request, 'Owner', 'Restricted');
    await inviteAndAccept(request, owner.token, owner.houseId, 'Tenant');
    const rw = await inviteAndAccept(request, owner.token, owner.houseId, 'CollaboratorRW');

    await loginWithSession(page, rw, owner.houseId);
    await page.getByTestId('members-avatars').click();
    const modal = page.getByTestId('members-modal');
    await expect(modal.getByTestId('member-row')).toHaveCount(3);
    await expect(modal.getByTestId('member-permissions')).toHaveCount(0);
  });
});
