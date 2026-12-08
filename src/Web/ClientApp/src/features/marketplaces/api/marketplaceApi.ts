import { http } from '../../../shared/api/httpClient';

export function listCredentials() {
  return http<any[]>('/api/marketplace-credentials');
}

export function createCredential(body: unknown) {
  return http('/api/marketplace-credentials', { method: 'POST', body: JSON.stringify(body) });
}

export function updateCredential(id: number, body: unknown) {
  return http(`/api/marketplace-credentials/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteCredential(id: number) {
  return http(`/api/marketplace-credentials/${id}`, { method: 'DELETE' });
}

export function runCredentialAction(id: number, action: string) {
  return http<any>(`/api/marketplace-credentials/${id}/${action}`, { method: 'POST' });
}

export function listIntegrationLogs(query: string) {
  return http<any[]>(`/api/integration-logs${query ? `?${query}` : ''}`);
}

export function listStoreLogs(credentialId: number) {
  return http<any[]>(`/api/integration-logs?credentialId=${credentialId}&take=10`);
}

export type PackingLabelLine = {
  name: string;
  quantity: number;
};

export type PackingLabel = {
  id: number;
  orderNumber: string;
  channel: string;
  customerName: string;
  city?: string | null;
  district?: string | null;
  cargoTrackingCode?: string | null;
  wantGiftPackage?: boolean;
  giftNote?: string | null;
  invoiceType?: string | null;
  taxId?: string | null;
  companyTitle?: string | null;
  lines: PackingLabelLine[];
};

export function listPackingLabels() {
  return http<PackingLabel[]>('/api/packing-labels');
}

export function listMarketplaceOrders(query: string) {
  return http<any[]>(`/api/MarketplaceOrders?${query}`);
}

export async function downloadOrderExcel(path: string, filename: string) {
  const response = await fetch(path, { credentials: 'include' });
  if (!response.ok) {
    throw new Error('Excel indirilemedi.');
  }
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  link.click();
  URL.revokeObjectURL(url);
}

export function listOrderAvailability(search = '') {
  const params = new URLSearchParams();
  if (search) params.set('search', search);
  return http<any[]>(`/api/orders/availability?${params.toString()}`);
}

export function createManualOrder(body: unknown) {
  return http<any>('/api/orders', { method: 'POST', body: JSON.stringify(body) });
}

export function previewOrderExcel(file: File) {
  const body = new FormData();
  body.append('file', file);
  return http<any[]>('/api/orders/import-excel?dryRun=true', { method: 'POST', body });
}

export function importOrderExcel(file: File) {
  const body = new FormData();
  body.append('file', file);
  return http<any[]>('/api/orders/import-excel?dryRun=false', { method: 'POST', body });
}

export function createMarketplaceOrder(body: unknown) {
  return http<any>('/api/MarketplaceOrders', { method: 'POST', body: JSON.stringify(body) });
}

export function setMarketplaceOrderStatus(id: number, body: unknown) {
  return http(`/api/MarketplaceOrders/${id}/status`, { method: 'PATCH', body: JSON.stringify(body) });
}

export function listMappings() {
  return http<any[]>('/api/MarketplaceMappings');
}

export function listMappingSyncs() {
  return http<any[]>('/api/MarketplaceMappings/syncs');
}

export function saveMapping(body: unknown) {
  return http('/api/MarketplaceMappings', { method: 'PUT', body: JSON.stringify(body) });
}

export function getMockState() {
  return http<any>('/mock-marketplaces/state');
}

export function simulateMockOrder(body: unknown) {
  return http<any>('/mock-marketplaces/simulate-order', { method: 'POST', body: JSON.stringify(body) });
}

export function cancelMockOrder(channel: string, orderNumber: string) {
  return http(`/mock-marketplaces/cancel-order/${channel}/${encodeURIComponent(orderNumber)}`, { method: 'POST' });
}
