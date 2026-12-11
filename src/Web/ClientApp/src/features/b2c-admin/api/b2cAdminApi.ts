import { http } from '../../../shared/api/httpClient';

export type B2CSettings = {
  hideUncategorizedProducts: boolean;
  hideOutOfStockProducts: boolean;
  safetyStockBuffer: number;
  storefrontTitle?: string | null;
  announcementText?: string | null;
  heroBannerText?: string | null;
  logoUrl?: string | null;
  primaryColor?: string | null;
  contactAddress?: string | null;
  contactPhone?: string | null;
  contactEmail?: string | null;
  taxOffice?: string | null;
  aboutText?: string | null;
  deliveryReturnsText?: string | null;
  distanceSalesText?: string | null;
  kvkkText?: string | null;
  b2CShippingFee: number;
  b2CFreeShippingThreshold: number;
  b2CBankAccountInfo?: string | null;
  /** Vitrin kart ve havale tahsilatlarının yazıldığı banka hesabı; seçilmezse kart/havale siparişi alınmaz. */
  b2CCollectionBankAccountId?: number | null;
  bankAccountOptions?: B2CBankOption[];
  /** Checkout'ta "Mağazadan Teslim" seçeneği. */
  b2CStorePickupEnabled?: boolean;
};

export type B2CBankOption = { id: number; code: string; name: string };

export type B2CCatalogItem = {
  stockCardId: number;
  code: string;
  name: string;
  categoryId: number;
  categoryName: string;
  isUncategorized: boolean;
  onHand: number;
  storefrontQuantity: number;
  isPublished: boolean;
  salePrice: number;
  isFeatured: boolean;
  displayOrder: number;
  visibilityWarnings: string[];
};

export type B2COrder = {
  id: number;
  orderNumber: string;
  documentNo: string;
  orderDate: string;
  customerName: string;
  phone?: string | null;
  paymentMethod?: string | null;
  paymentStatus?: string | number | null;
  transferReceived: boolean;
  status: string;
  cargoTrackingCode?: string | null;
  deliveryMethod?: DeliveryMethod;
  carrierId?: number | null;
  carrierName?: string | null;
  trackingUrl?: string | null;
  wantGiftPackage?: boolean;
  giftNote?: string | null;
  invoiceType?: string | null;
  taxId?: string | null;
  companyTitle?: string | null;
  returnRequested?: boolean;
  returnRequestNote?: string | null;
  returnRequestedAt?: string | null;
  shippingFee: number;
  total: number;
};

export type B2CBulkAction =
  | 'Publish'
  | 'Unpublish'
  | 'SetCategory'
  | 'SetFeatured'
  | 'UnsetFeatured'
  | 'UpdatePrice'
  | 'AutoOrder';

export type B2CPriceMode = 'CopyStorePrice' | 'PercentageAdjust' | 'FixedPrice';

export type B2CStorefrontCategory = {
  id: number;
  code: string;
  name: string;
  isVisibleOnB2C: boolean;
  b2CMenuOrder: number;
  b2CDisplayName?: string | null;
  coverImageUrl?: string | null;
  showAsCollectionBubble?: boolean;
  collectionBadge?: string | null;
  productCount: number;
};

export type B2CIntegration = {
  isStorefrontActive: boolean;
  /** Yalnızca oluşturma/yenileme yanıtında bir kez dolu gelir. */
  apiKey?: string | null;
  apiKeyMasked?: string | null;
  hasApiKey: boolean;
  webhookUrl?: string | null;
  autoSyncNewProducts: boolean;
  syncIntervalMinutes: number;
  updatedAt: string;
  listingCount: number;
  publishedCount: number;
  categorySettingCount: number;
};

export type B2CIntegrationLog = {
  id: number;
  source: string;
  operation: string;
  affectedRecords: number;
  isSuccess: boolean;
  detail?: string | null;
  createdAt: string;
};

export type B2CIntegrationSchema = {
  tables: { tableName: string; columns: string[] }[];
  stats: {
    listingCount: number;
    publishedCount: number;
    categorySettingCount: number;
    logCount: number;
    isStorefrontActive: boolean;
  };
  sampleSql: string[];
  sampleApi: string[];
};

export type B2CCustomersSummary = {
  customerCount: number;
  orderCount: number;
  orderTotal: number;
  customers: B2CCustomerRow[];
};

export type B2CCustomerRow = {
  id: number;
  fullName: string;
  email: string;
  phone?: string | null;
  isCorporate: boolean;
  createdAt: string;
  orderCount: number;
  orderTotal: number;
};

export function getB2CSettings() {
  return http<B2CSettings>('/api/B2CAdmin/settings');
}

export function saveB2CSettings(body: B2CSettings) {
  return http<B2CSettings>('/api/B2CAdmin/settings', { method: 'PUT', body: JSON.stringify(body) });
}

export function uploadB2CLogo(file: File) {
  const body = new FormData();
  body.append('file', file);
  return http<B2CSettings>('/api/B2CAdmin/settings/logo', { method: 'POST', body });
}

export function listB2CCatalog() {
  return http<B2CCatalogItem[]>('/api/B2CAdmin/catalog');
}

export function saveB2CCatalogItem(id: number, body: {
  categoryId: number;
  isPublished: boolean;
  salePrice: number;
  isFeatured: boolean;
  displayOrder: number;
}) {
  return http(`/api/B2CAdmin/catalog/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function bulkUpdateB2CCatalog(body: {
  action: B2CBulkAction;
  stockCardIds: number[];
  categoryId?: number;
  priceMode?: B2CPriceMode;
  percentage?: number;
  fixedPrice?: number;
  autoOrderStart?: number;
  autoOrderStep?: number;
}) {
  return http<{ updatedCount: number }>('/api/B2CAdmin/products/bulk-update', {
    method: 'POST',
    body: JSON.stringify(body),
  });
}

export async function exportB2CCatalogExcel() {
  const response = await fetch('/api/B2CAdmin/products/export-excel', { credentials: 'include' });
  if (!response.ok) throw new Error('Excel indirilemedi.');
  const blob = await response.blob();
  const disposition = response.headers.get('content-disposition') || '';
  const match = /filename[^;=\n]*=((['"]).*?\2|[^;\n]*)/.exec(disposition);
  const fileName = match?.[1]?.replace(/['"]/g, '') || 'b2c-katalog.xlsx';
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = fileName;
  anchor.click();
  URL.revokeObjectURL(url);
}

export function importB2CCatalogExcel(file: File) {
  const body = new FormData();
  body.append('file', file);
  return http<{ updatedCount: number; errors: string[] }>('/api/B2CAdmin/products/import-excel', {
    method: 'POST',
    body,
  });
}

export function listB2CStorefrontCategories() {
  return http<B2CStorefrontCategory[]>('/api/B2CAdmin/categories');
}

export function saveB2CStorefrontCategory(id: number, body: {
  isVisibleOnB2C: boolean;
  b2CMenuOrder: number;
  b2CDisplayName?: string | null;
  coverImageUrl?: string | null;
  showAsCollectionBubble?: boolean;
  collectionBadge?: string | null;
}) {
  return http<B2CStorefrontCategory>(`/api/B2CAdmin/categories/${id}`, {
    method: 'PUT',
    body: JSON.stringify(body),
  });
}

export function getB2CIntegration() {
  return http<B2CIntegration>('/api/B2CAdmin/integration');
}

export function saveB2CIntegration(body: {
  isStorefrontActive: boolean;
  webhookUrl?: string | null;
  autoSyncNewProducts: boolean;
  syncIntervalMinutes: number;
  rotateApiKey?: boolean;
}) {
  return http<B2CIntegration>('/api/B2CAdmin/integration', {
    method: 'PUT',
    body: JSON.stringify(body),
  });
}

export function listB2CIntegrationLogs() {
  return http<B2CIntegrationLog[]>('/api/B2CAdmin/integration/logs');
}

export function getB2CIntegrationSchema() {
  return http<B2CIntegrationSchema>('/api/B2CAdmin/integration/schema-info');
}

export type B2CSystemParameters = {
  unpublishWhenOutOfStock: boolean;
  hideUncategorizedProducts: boolean;
  autoCreateListingForNewProducts: boolean;
  useStorePriceWhenB2CPriceZero: boolean;
  allowCustomerCancelBeforeShipment: boolean;
  safetyStockBuffer: number;
  unpaidWireTransferCancelHours: number;
  /** Vitrinin herkese açık adresi; e-arşiv internet satışı faturasına yazılır. */
  storefrontUrl?: string | null;
  updatedAt: string;
};

export type B2CIntegrationQueryPreview = {
  columns: string[];
  rows: (string | number | boolean | null)[][];
  rowCount: number;
};

export function getB2CSystemParameters() {
  return http<B2CSystemParameters>('/api/B2CAdmin/system-parameters');
}

export function saveB2CSystemParameters(body: Omit<B2CSystemParameters, 'updatedAt'>) {
  return http<B2CSystemParameters>('/api/B2CAdmin/system-parameters', {
    method: 'PUT',
    body: JSON.stringify(body),
  });
}

export type B2CPreviewTable = 'listings' | 'categories' | 'config' | 'logs';

export function previewB2CIntegrationQuery(table: B2CPreviewTable, search?: string) {
  return http<B2CIntegrationQueryPreview>('/api/B2CAdmin/integration-queries/preview', {
    method: 'POST',
    body: JSON.stringify({ table, search: search || null }),
  });
}

export type B2CApiTestResult = { status: number; statusText: string; body: string };

/** Dış entegrasyon ucunu verilen anahtarla dener; hata durumunda da yanıtı döndürür. */
export async function testB2CSyncProducts(apiKey: string, jsonBody: string): Promise<B2CApiTestResult> {
  const response = await fetch('/api/b2c-integration/sync-products', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-B2C-Api-Key': apiKey },
    body: jsonBody,
  });
  return { status: response.status, statusText: response.statusText, body: await response.text() };
}

export function getB2CCustomers() {
  return http<B2CCustomersSummary>('/api/B2CAdmin/customers');
}

export function listB2COrders() {
  return http<B2COrder[]>('/api/B2CAdmin/orders');
}

export function confirmB2CTransfer(id: number) {
  return http(`/api/B2CAdmin/orders/${id}/transfer`, { method: 'POST' });
}

export function resolveB2CReturnRequest(id: number) {
  return http<B2COrder>(`/api/B2CAdmin/orders/${id}/return-resolve`, { method: 'POST' });
}

export type B2CCoupon = {
  id: number;
  code: string;
  discountType: 'Percentage' | 'FixedAmount';
  discountValue: number;
  minCartTotal: number;
  usageLimit: number;
  usedCount: number;
  expiresAt?: string | null;
  isActive: boolean;
};

export function listB2CCoupons() {
  return http<B2CCoupon[]>('/api/B2CAdmin/coupons');
}

export function createB2CCoupon(body: Omit<B2CCoupon, 'id' | 'usedCount'>) {
  return http<B2CCoupon>('/api/B2CAdmin/coupons', { method: 'POST', body: JSON.stringify(body) });
}

export function setB2CCouponActive(id: number, isActive: boolean) {
  return http<B2CCoupon>(`/api/B2CAdmin/coupons/${id}`, { method: 'PUT', body: JSON.stringify({ isActive }) });
}

export type DeliveryMethod = 'Cargo' | 'StorePickup';

export type Carrier = {
  id: number;
  name: string;
  trackingUrlTemplate?: string | null;
  /** E-arşiv internet satışı faturası için VKN (10) veya TCKN (11 hane). */
  taxNumber?: string | null;
  isActive: boolean;
  isDefault: boolean;
};

export type CarrierInput = Omit<Carrier, 'id'>;

export function listCarriers() {
  return http<Carrier[]>('/api/B2CAdmin/carriers');
}

export function createCarrier(body: CarrierInput) {
  return http<Carrier>('/api/B2CAdmin/carriers', { method: 'POST', body: JSON.stringify(body) });
}

export function updateCarrier(id: number, body: CarrierInput) {
  return http<Carrier>(`/api/B2CAdmin/carriers/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function setB2COrderCarrier(orderId: number, carrierId: number) {
  return http(`/api/B2CAdmin/orders/${orderId}/carrier`, { method: 'PUT', body: JSON.stringify({ carrierId }) });
}
