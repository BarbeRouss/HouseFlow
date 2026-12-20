import { APIRequestContext, Page, expect } from '@playwright/test';
import { addRefreshCookie, createHouseViaApi, registerViaApi } from './auth';

/**
 * API seeding for the maintenance pages (P07 dashboard, P10 device): build the data through the
 * API, then log the browser in with the refresh cookie — the tests exercise the pages under test,
 * not the onboarding UI.
 */
export const API_URL = process.env.API_URL || `http://localhost:${process.env.API_PORT || 5203}`;

export type Session = { token: string; refreshCookie: string; userId: string };

/**
 * « Date de la dernière intervention » n months ago, as the `lastInterventionDate` the API takes (yyyy-MM-dd): the 1st of that
 * month, so the API records the intervention there. Without it (`lastInterventionDate` omitted) a type is created without any
 * intervention: « À renseigner » (no due date) in « Après la dernière fois », the grid from today in « À date fixe » (#478).
 */
export function monthsAgo(n: number): string {
  const d = new Date();
  d.setDate(1);
  d.setMonth(d.getMonth() - n);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-01`;
}

/** yyyy-mm-dd, n days from now (a date n >= 1 days ahead of the UTC day is always in the future, whatever the time zone of the browser). */
export function isoDaysAhead(n: number): string {
  return isoDaysAgo(-n);
}

/** yyyy-mm-dd, today in the time zone of the machine (the browser's date: what M3 prefills, #489). */
export function localToday(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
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
    name: string; intervalMonths?: number | null; lastInterventionDate?: string; notes?: string;
    scheduleMode?: 'AfterLastTime' | 'FixedDate'; anchorDay?: number; anchorMonth?: number; anchorYear?: number;
  },
): Promise<string> {
  const res = await request.post(`${API_URL}/api/v1/devices/${deviceId}/maintenances`, {
    headers: auth(s.token),
    data: { intervalMonths: 12, ...type },
  });
  expect(res.ok(), `create maintenance type: HTTP ${res.status()}`).toBeTruthy();
  return (await res.json()).id;
}

/** The maintenance types of a device as the API returns them (name, nextDueDate — null when « À renseigner » —, status…). */
export async function listMaintenances(
  request: APIRequestContext,
  s: Session,
  deviceId: string,
): Promise<Array<{ id: string; name: string; nextDueDate: string | null; daysUntilDue: number | null; status: string; lastInterventionDate: string | null }>> {
  const res = await request.get(`${API_URL}/api/v1/devices/${deviceId}/maintenances`, { headers: auth(s.token) });
  expect(res.ok(), `list maintenance types: HTTP ${res.status()}`).toBeTruthy();
  return res.json();
}

export async function logRecord(
  request: APIRequestContext,
  s: Session,
  maintenanceId: string,
  record: { date: string; cost?: number; provider?: string; notes?: string },
): Promise<string> {
  const res = await request.post(`${API_URL}/api/v1/maintenances/${maintenanceId}/interventions`, {
    headers: auth(s.token),
    data: record,
  });
  expect(res.ok(), `log maintenance: HTTP ${res.status()}`).toBeTruthy();
  return (await res.json()).id;
}

/** Logs the browser in as this user and opens the given app path (e.g. /fr/dashboard). */
export async function openAs(page: Page, s: Session, path: string) {
  await addRefreshCookie(page.context(), s.refreshCookie);
  await page.goto(path);
}
