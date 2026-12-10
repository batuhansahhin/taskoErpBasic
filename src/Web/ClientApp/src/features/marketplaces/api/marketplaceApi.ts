import { http } from '../../../shared/api/httpClient';
import type {
  MarketplaceOperationType,
  MarketplaceOrderStatus,
  PaymentStatus,
  SalesChannel,
} from '../../../shared/api/enums';

export type MarketplaceCredential = {
  id: number;
  channel: SalesChannel;
  storeName: string;
  supplierOrMerchantId: string;
  apiKey: string;
  apiSecret: string;
  isActive: boolean;
  isSandbox: boolean;
  syncIntervalMinutes: number;
  nextSyncAt?: string | null;
  lastOrderSyncAt?: string | null;
  lastStockSyncAt?: string | null;
  lastSyncSummary?: string | null;
  lastErrorMessage?: string | null;
};

export type MarketplaceConnectionResult = { succeeded: boolean; message: string };

export type MarketplaceSyncResult = {
  pulled: number;
  ingested: number;
  stockPushed: number;
  succeeded: boolean;
  message?: string | null;
};

export type CredentialActionResult = Partial<MarketplaceConnectionResult & MarketplaceSyncResult>;

export type IntegrationLog = {
  id: number;
  marketplaceCredentialId?: number | null;
  createdAt: string;
  channel: SalesChannel;
  storeName: string;
  operationType: MarketplaceOperationType;
  isSuccess: boolean;
  friendlyMessage: string;
  technicalDetail?: string | null;
};

export type MarketplaceOrderListItem = {
  id: number;
  orderNumber: string;
  channel: SalesChannel;
  orderDate: string;
  customerName: string;
  city?: string | null;
  district?: string | null;
  cargoTrackingCode?: string | null;
  status: MarketplaceOrderStatus;
  documentNo: string;
  total: number;
};

export type MarketplaceOrderResult = {
  id: number;
  orderNumber: string;
  documentNo: string;
  total: number;
  shippingFee: number;
  discountAmount: number;
  bankAccountInfo?: string | null;
  status: MarketplaceOrderStatus;
  paymentRedirectUrl?: string | null;
  paymentStatus: PaymentStatus;
};

export type OrderAvailability = {
  id: number;
  code: string;
  name: string;
  barcode?: string | null;
  netQuantity: number;
};

export type OrderImportRow = {
  rowNumber: number;
  orderNumber: string;
  isValid: boolean;
  error?: string | null;
  documentNo?: string | null;
};

export type MarketplaceSyncQueueItem = {
  id: number;
  stockCardId: number;
  code: string;
  name: string;
  quantity: number;
  status: string;
};

export function listCredentials() {
  return http<MarketplaceCredential[]>('/api/marketplace-credentials');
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
  return http<CredentialActionResult>(`/api/marketplace-credentials/${id}/${action}`, { method: 'POST' });
}

export function listIntegrationLogs(query: string) {
  return http<IntegrationLog[]>(`/api/integration-logs${query ? `?${query}` : ''}`);
}

export function listStoreLogs(credentialId: number) {
  return http<IntegrationLog[]>(`/api/integration-logs?credentialId=${credentialId}&take=10`);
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
  deliveryMethod?: 'Cargo' | 'StorePickup';
  carrierName?: string | null;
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
  return http<MarketplaceOrderListItem[]>(`/api/MarketplaceOrders?${query}`);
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
  return http<OrderAvailability[]>(`/api/orders/availability?${params.toString()}`);
}

export function createManualOrder(body: unknown) {
  return http<MarketplaceOrderResult>('/api/orders', { method: 'POST', body: JSON.stringify(body) });
}

export function previewOrderExcel(file: File) {
  const body = new FormData();
  body.append('file', file);
  return http<OrderImportRow[]>('/api/orders/import-excel?dryRun=true', { method: 'POST', body });
}

export function importOrderExcel(file: File) {
  const body = new FormData();
  body.append('file', file);
  return http<OrderImportRow[]>('/api/orders/import-excel?dryRun=false', { method: 'POST', body });
}

export function createMarketplaceOrder(body: unknown) {
  return http<MarketplaceOrderResult>('/api/MarketplaceOrders', { method: 'POST', body: JSON.stringify(body) });
}

export function setMarketplaceOrderStatus(id: number, body: unknown) {
  return http(`/api/MarketplaceOrders/${id}/status`, { method: 'PATCH', body: JSON.stringify(body) });
}

export type MarketplaceMapping = {
  id: number;
  stockCardId: number;
  code: string;
  name: string;
  barcode?: string | null;
  isBundle: boolean;
  channel: SalesChannel;
  externalSku?: string | null;
  externalBarcode: string;
  lastSyncedQuantity: number;
  lastSyncAt?: string | null;
  syncStatus: string;
};

export function listMappings() {
  return http<MarketplaceMapping[]>('/api/MarketplaceMappings');
}

export function listMappingSyncs() {
  return http<MarketplaceSyncQueueItem[]>('/api/MarketplaceMappings/syncs');
}

export function saveMapping(body: unknown) {
  return http('/api/MarketplaceMappings', { method: 'PUT', body: JSON.stringify(body) });
}

export type MockOrder = {
  channel: string;
  packageId: number;
  orderNumber: string;
  status: string;
  customerName: string;
  city: string;
  district: string;
  cargoTrackingCode: string;
  barcode: string;
  quantity: number;
  price: number;
  createdAt: string;
};

export type MockStockNotice = {
  channel: string;
  barcode: string;
  quantity: number;
  receivedAt: string;
};

export type MockMarketplaceState = {
  orders: MockOrder[];
  stock: MockStockNotice[];
};

export type MockOrderDraft = {
  channel: string;
  externalBarcode: string;
  quantity: number;
  customerName: string;
  city: string;
  district: string;
  price: number;
};

export function getMockState() {
  return http<MockMarketplaceState | null>('/mock-marketplaces/state');
}

export function simulateMockOrder(body: MockOrderDraft) {
  return http<MockOrder>('/mock-marketplaces/simulate-order', { method: 'POST', body: JSON.stringify(body) });
}

export function cancelMockOrder(channel: string, orderNumber: string) {
  return http(`/mock-marketplaces/cancel-order/${channel}/${encodeURIComponent(orderNumber)}`, { method: 'POST' });
}
