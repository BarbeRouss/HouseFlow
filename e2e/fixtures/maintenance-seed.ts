import { APIRequestContext, Locator, Page, expect } from '@playwright/test';
import { addRefreshCookie, createHouseViaApi, registerViaApi } from './auth';

/**
 * API seeding for the maintenance pages (P07 dashboard, P10 device): build the data through the
 * API, then log the browser in with the refresh cookie — the tests exercise the pages under test,
 * not the onboarding UI.
 */
export const API_URL = process.env.API_URL || `http://localhost:${process.env.API_PORT || 5203}`;

export type Session = { token: string; refreshCookie: string; userId: string };

export type LastIntervention =
  | { kind: 'Unknown' }
  | { kind: 'Older' }
  | { kind: 'Month'; year: number; month: number };

/** « Dernière intervention » n months ago (month precision): the API records it on the 1st of that month. */
export function monthsAgo(n: number): LastIntervention {
  const d = new Date();
  d.setDate(1);
  d.setMonth(d.getMonth() - n);
  return { kind: 'Month', year: d.getFullYear(), month: d.getMonth() + 1 };
}

/** yyyy-mm-dd, n days from now (Paris is ahead of UTC: a UTC date n >= 1 days ahead is always in the future). */
export function isoDaysAhead(n: number): string {
  return isoDaysAgo(-n);
}

/** yyyy-mm-dd, n days ago. */
export function isoDaysAgo(n: number): string {
  const d = new Date();
  d.setDate(d.getDate() - n);
  return d.toISOString().split('T')[0];
}

function auth(token: string) {
  return { Authorization: `Bearer ${token}` };
}

export async function registerUser(request: APIRequestContext, firstName = 'Maint', lastName = 'Tester'): Promise<Session> {
  const user = await registerViaApi(request, { firstName, lastName });
  return { token: user.token, refreshCookie: user.refreshCookie, userId: user.userId };
}

export async function createHouse(request: APIRequestContext, s: Session, name = 'Maison des Lilas'): Promise<string> {
  return createHouseViaApi(request, s.token, name);
}

export async function createDevice(
  request: APIRequestContext,
  s: Session,
  houseId: string,
  device: { name: string; type?: string; brand?: string; model?: string; installDate?: string },
): Promise<string> {
  const res = await request.post(`${API_URL}/api/v1/houses/${houseId}/devices`, {
    headers: auth(s.token),
    data: { type: 'Autre', ...device },
  });
  expect(res.ok(), `create device: HTTP ${res.status()}`).toBeTruthy();
  return (await res.json()).id;
}

export async function createType(
  request: APIRequestContext,
  s: Session,
  deviceId: string,
  type: {
    name: string; periodicity?: string; customMonths?: number; lastIntervention?: LastIntervention; notes?: string;
    scheduleMode?: 'AfterLastTime' | 'FixedDate'; anchorDay?: number; anchorMonth?: number; anchorYear?: number;
  },
): Promise<string> {
  const res = await request.post(`${API_URL}/api/v1/devices/${deviceId}/maintenances`, {
    headers: auth(s.token),
    data: { periodicity: 'Annual', lastIntervention: { kind: 'Unknown' }, ...type },
  });
  expect(res.ok(), `create maintenance type: HTTP ${res.status()}`).toBeTruthy();
  return (await res.json()).id;
}

export async function logRecord(
  request: APIRequestContext,
  s: Session,
  maintenanceId: string,
  record: { date: string; cost?: number; provider?: string; notes?: string },
): Promise<string> {
  const res = await request.post(`${API_URL}/api/v1/maintenances/${maintenanceId}/interventions`, {
    headers: auth(s.token),
    data: { ...record, date: `${record.date}T00:00:00.000Z` },
  });
  expect(res.ok(), `log maintenance: HTTP ${res.status()}`).toBeTruthy();
  return (await res.json()).id;
}

/** Logs the browser in as this user and opens the given app path (e.g. /fr/dashboard). */
export async function openAs(page: Page, s: Session, path: string) {
  await addRefreshCookie(page.context(), s.refreshCookie);
  await page.goto(path);
}

/**
 * M4 (#470): the « Planification » line is folded in creation and open in edition when the type has a fixed date.
 * Opens it when it is not open yet (no-op otherwise), so a test can drive the two choices and the anchor fields.
 */
export async function openSchedule(modal: Locator) {
  const toggle = modal.getByTestId('type-schedule-toggle');
  await expect(toggle).toBeVisible();
  if ((await toggle.getAttribute('aria-expanded')) !== 'true') await toggle.click();
  await expect(toggle).toHaveAttribute('aria-expanded', 'true');
}

/** M4 (#470): the memo field sits behind « + Ajouter un mémo » unless the type already has one (no-op then). */
export async function openMemo(modal: Locator) {
  const add = modal.getByTestId('type-memo-add');
  if (await add.count()) await add.click();
  await expect(modal.getByTestId('type-memo')).toBeVisible();
}
