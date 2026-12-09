import { http } from '../../../shared/api/httpClient';
import { readRawPreference, removePreference, writePreference } from '../../../shared/storage/preferences';

const preferenceName = 'b2b.session';

export type B2BSession = {
  sessionKey: string;
  customerId: number;
  code: string;
  name: string;
  dealerLoginCode: string;
};

export type B2BCatalogItem = {
  id: number;
  code: string;
  name: string;
  b2bWholesalePrice: number;
  b2bMinOrderQuantity: number;
  quantity: number;
};

export type B2BLedgerEntry = {
  id: number;
  entryType: string;
  transactionDate: string;
  amount: number;
  documentNo?: string | null;
  note?: string | null;
};

export type B2BAccount = {
  creditLimit: number;
  currentBalance: number;
  remainingLimit: number;
  entries: B2BLedgerEntry[];
};

export type B2BOrderResult = {
  id: number;
  documentNo: string;
  total: number;
  currentBalance: number;
};

function isB2BSession(value: unknown): value is B2BSession {
  return typeof value === 'object' && value !== null && typeof (value as { sessionKey?: unknown }).sessionKey === 'string';
}

export function readB2BSession(): B2BSession | null {
  const value = readRawPreference(preferenceName);
  return isB2BSession(value) ? value : null;
}

export function clearB2BSession() {
  removePreference(preferenceName);
}

function authHeaders(): Record<string, string> {
  const session = readB2BSession();
  return session?.sessionKey ? { Authorization: `Bearer ${session.sessionKey}` } : {};
}

export async function loginB2B(dealerLoginCode: string, password: string) {
  const session = await http<B2BSession>('/api/b2b/login', {
    method: 'POST',
    body: JSON.stringify({ dealerLoginCode, password }),
  });
  writePreference(preferenceName, session);
  return session;
}

export function getB2BCatalog() {
  return http<B2BCatalogItem[]>('/api/b2b/catalog', { headers: authHeaders() });
}

export function getB2BAccount() {
  return http<B2BAccount>('/api/b2b/account', { headers: authHeaders() });
}

export function placeB2BOrder(paymentType: 'OpenAccount' | 'Transfer', lines: { productId: number; quantity: number }[]) {
  return http<B2BOrderResult>('/api/b2b/orders', {
    method: 'POST',
    headers: authHeaders(),
    body: JSON.stringify({ paymentType, lines }),
  });
}
