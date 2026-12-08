import { http } from '../../../shared/api/httpClient';
import { readMigratedLocalStorage } from '../../../shared/utils/localStorageMigrate';

const storageKey = 'tasko-b2c-customer';

export type StorefrontSession = {
  accessToken: string;
  customerId: number;
  fullName: string;
  email: string;
};

export type StorefrontProfile = {
  id: number;
  fullName: string;
  email: string;
  phone?: string | null;
  taxId?: string | null;
  taxOffice?: string | null;
  companyTitle?: string | null;
  isCorporate: boolean;
};

export type StorefrontAddress = {
  id: number;
  title: string;
  recipientName: string;
  phone?: string | null;
  city: string;
  district?: string | null;
  fullAddress: string;
  isDefault: boolean;
};

export type StorefrontAccountOrderLine = {
  name: string;
  slug: string;
  quantity: number;
  unitPrice: number;
};

export type StorefrontAccountOrderStage = {
  key: string;
  label: string;
  done: boolean;
  current: boolean;
};

export type StorefrontAccountOrder = {
  id: number;
  orderNumber: string;
  documentNo: string;
  orderDate: string;
  status: string;
  statusKey?: string;
  cargoTrackingCode?: string | null;
  wantGiftPackage: boolean;
  giftNote?: string | null;
  invoiceType?: string | null;
  taxId?: string | null;
  companyTitle?: string | null;
  returnRequested?: boolean;
  returnRequestNote?: string | null;
  canRequestReturn?: boolean;
  shippingFee: number;
  discountAmount: number;
  total: number;
  canCancel: boolean;
  stages?: StorefrontAccountOrderStage[];
  lines: StorefrontAccountOrderLine[];
};

export function readStorefrontSession(): StorefrontSession | null {
  try {
    const raw = readMigratedLocalStorage(storageKey);
    return raw ? JSON.parse(raw) as StorefrontSession : null;
  } catch {
    return null;
  }
}

export function saveStorefrontSession(session: StorefrontSession) {
  localStorage.setItem(storageKey, JSON.stringify(session));
  window.dispatchEvent(new Event('tasko-b2c-customer'));
}

export function clearStorefrontSession() {
  localStorage.removeItem(storageKey);
  window.dispatchEvent(new Event('tasko-b2c-customer'));
}

function authHeaders(): Record<string, string> {
  const session = readStorefrontSession();
  return session?.accessToken ? { Authorization: `Bearer ${session.accessToken}` } : {};
}

function withAuth(extra?: HeadersInit) {
  const headers = new Headers(extra);
  for (const [name, value] of Object.entries(authHeaders())) {
    if (!headers.has(name)) headers.set(name, value);
  }
  return headers;
}

function authHttp<T>(path: string, options: RequestInit = {}) {
  return http<T>(path, {
    ...options,
    headers: withAuth(options.headers),
  });
}

export function registerStorefrontCustomer(body: { fullName: string; email: string; phone?: string; password: string }) {
  return http<StorefrontSession>('/api/storefront/auth/register', { method: 'POST', body: JSON.stringify(body) })
    .then(session => {
      saveStorefrontSession(session);
      return session;
    });
}

export function loginStorefrontCustomer(body: { email: string; password: string }) {
  return http<StorefrontSession>('/api/storefront/auth/login', { method: 'POST', body: JSON.stringify(body) })
    .then(session => {
      saveStorefrontSession(session);
      return session;
    });
}

export function listStorefrontFavorites() {
  return authHttp<import('./storefrontApi').StorefrontProduct[]>('/api/storefront/account/favorites');
}

export function addStorefrontFavorite(slug: string) {
  return authHttp<import('./storefrontApi').StorefrontProduct[]>('/api/storefront/account/favorites', {
    method: 'POST',
    body: JSON.stringify({ slug }),
  });
}

export function removeStorefrontFavorite(slug: string) {
  return authHttp<import('./storefrontApi').StorefrontProduct[]>(
    `/api/storefront/account/favorites/${encodeURIComponent(slug)}`,
    { method: 'DELETE' },
  );
}

export function mergeStorefrontFavorites(slugs: string[]) {
  return authHttp<import('./storefrontApi').StorefrontProduct[]>('/api/storefront/account/favorites/merge', {
    method: 'POST',
    body: JSON.stringify({ slugs }),
  });
}

export function logoutStorefrontCustomer() {
  clearStorefrontSession();
}

export function getStorefrontProfile() {
  return authHttp<StorefrontProfile>('/api/storefront/account/profile');
}

export function updateStorefrontProfile(body: Partial<StorefrontProfile> & { currentPassword?: string; newPassword?: string }) {
  return authHttp<StorefrontProfile>('/api/storefront/account/profile', { method: 'PUT', body: JSON.stringify(body) });
}

export function listStorefrontAddresses() {
  return authHttp<StorefrontAddress[]>('/api/storefront/account/addresses');
}

export function createStorefrontAddress(body: Omit<StorefrontAddress, 'id'>) {
  return authHttp<StorefrontAddress>('/api/storefront/account/addresses', { method: 'POST', body: JSON.stringify(body) });
}

export function updateStorefrontAddress(id: number, body: Omit<StorefrontAddress, 'id'>) {
  return authHttp<StorefrontAddress>(`/api/storefront/account/addresses/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteStorefrontAddress(id: number) {
  return authHttp(`/api/storefront/account/addresses/${id}`, { method: 'DELETE' });
}

export function listStorefrontAccountOrders() {
  return authHttp<StorefrontAccountOrder[]>('/api/storefront/account/orders');
}

export function cancelStorefrontAccountOrder(id: number) {
  return authHttp<StorefrontAccountOrder>(`/api/storefront/account/orders/${id}/cancel`, { method: 'POST' });
}

export function requestStorefrontReturn(id: number, note?: string) {
  return authHttp<StorefrontAccountOrder>(`/api/storefront/account/orders/${id}/return`, {
    method: 'POST',
    body: JSON.stringify({ note }),
  });
}

export function storefrontCheckoutAuthHeaders(): Record<string, string> {
  return authHeaders();
}
