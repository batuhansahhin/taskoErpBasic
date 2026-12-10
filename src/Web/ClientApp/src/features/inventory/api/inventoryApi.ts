import { http } from '../../../shared/api/httpClient';

import type { DocumentStatus, SalesChannel, StockDocumentType } from '../../../shared/api/enums';

export type { DocumentStatus, SalesChannel, StockDocumentType };

export type LookupItem = { id: number; title?: string | null };

export type StockEntryBalance = { warehouseId: number; quantity: number };

export type StockEntryCardLookup = {
  id: number;
  title: string;
  code: string;
  name: string;
  barcode: string;
  barcodes: string[];
  lastUnitCost: number;
  balances: StockEntryBalance[];
};

export type StockEntryLookups = {
  warehouses: LookupItem[];
  stockCards: StockEntryCardLookup[];
  suppliers: LookupItem[];
};

export type StockEntryListItem = {
  id: number;
  documentNo: string;
  documentDate: string;
  warehouseName: string;
  status: DocumentStatus;
  totalQuantity: number;
  /** Stoku artıran satırlar (sayımda fazla). */
  inQuantity: number;
  /** Stoku azaltan satırlar (sayımda eksik). */
  outQuantity: number;
  postedStockQuantity: number;
};

export type StockEntryLine = {
  code: string;
  name: string;
  barcode: string;
  quantity: number;
  unitCost: number;
  note?: string | null;
  /** 1 giriş, -1 çıkış; null ise belgenin yönü. */
  movementSign?: number | null;
};

export type StockEntryDetail = {
  id: number;
  documentNo: string;
  documentDate: string;
  warehouseName: string;
  description?: string | null;
  status: DocumentStatus;
  movementSign?: number | null;
  lines: StockEntryLine[];
};

/** Excel'den çözülen geçerli satır; `unitCost` null ise maliyet kayıtta backend kuralıyla dolar. */
export type StockEntryExcelLine = {
  rowNumber: number;
  stockCardId: number;
  code: string;
  name: string;
  barcode: string;
  quantity: number;
  unitCost?: number | null;
  note?: string | null;
};

export type StockEntryExcelError = { rowNumber: number; message: string };

export type StockEntryExcelImport = {
  lines: StockEntryExcelLine[];
  errors: StockEntryExcelError[];
};

export type ProductLookupItem = {
  id: number;
  code: string;
  name: string;
  barcode?: string | null;
  categoryId: number;
  categoryName: string;
  productType: string;
  isBundle: boolean;
  parentProductId?: number | null;
  effectiveUnitCost: number;
};

export type ChannelPriceRow = {
  channel: SalesChannel;
  salePrice: number;
  vatRate: number;
  commissionRate: number;
  outgoingShippingCost: number;
  returnShippingCost: number;
  extraLogisticsFee: number;
  packagingCost: number;
  platformServiceFee: number;
  withholdingTaxRate: number;
  adCostRate: number;
  estimatedReturnRate: number;
  damageLossRate: number;
  isActive: boolean;
  commissionAmount: number;
  serviceVat: number;
  withholding: number;
  adCost: number;
  channelDeduction: number;
  returnRisk: number;
  returnCostCredit: number;
  damageCost: number;
  netVat: number;
  netProfit: number;
  marginPercent: number;
};

export type ChannelPriceList = {
  stockCardId: number;
  name: string;
  isBundle: boolean;
  unitCost: number;
  channels: ChannelPriceRow[];
};

export type StockLedgerItem = {
  lineId: number;
  documentId: number;
  documentNo: string;
  documentDate: string;
  documentType: StockDocumentType;
  channel?: SalesChannel | null;
  warehouseId: number;
  warehouseName: string;
  stockCardId: number;
  code: string;
  name: string;
  barcode?: string | null;
  quantity: number;
  direction: number;
  signedQuantity: number;
  unitCost: number;
  unitPrice: number;
  channelDeduction: number;
  netProfit: number;
};

export type StockLedgerPage = {
  items: StockLedgerItem[];
  page: number;
  pageSize: number;
  totalCount: number;
};

export type StockMovementResult = {
  documentId?: number | null;
  documentNo?: string | null;
  documentType?: StockDocumentType | null;
  availableQuantity: number;
  unitCost: number;
  rowVersion: number;
};

export function getStockEntryLookups() {
  return http<StockEntryLookups>('/api/StockEntries/lookups');
}

export function listStockEntries(documentType: string) {
  return http<StockEntryListItem[]>(`/api/StockEntries?documentType=${documentType}`);
}

export function getStockEntry(id: number) {
  return http<StockEntryDetail>(`/api/StockEntries/${id}`);
}

export function attachStockCardBarcode(stockCardId: number, barcode: string) {
  return http(`/api/StockCards/${stockCardId}/barcodes`, { method: 'POST', body: JSON.stringify({ barcode }) });
}

export function createStockEntry(body: unknown) {
  return http('/api/StockEntries', { method: 'POST', body: JSON.stringify(body) });
}

export function postStockEntry(id: number) {
  return http(`/api/StockEntries/${id}/post`, { method: 'POST' });
}

/** Excel türü: `entry` Devir Girişi / Manuel Giriş, `count` Sayım (sayılan miktar, 0 geçerli). */
export type StockEntryExcelKind = 'entry' | 'count';

export async function downloadStockEntryExcelTemplate(kind: StockEntryExcelKind = 'entry') {
  const response = await fetch(`/api/StockEntries/excel-template?kind=${kind}`, { credentials: 'include' });
  if (!response.ok) throw new Error('Taslak Excel indirilemedi.');
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = kind === 'count' ? 'sayim-sablonu.xlsx' : 'stok-giris-sablonu.xlsx';
  link.click();
  URL.revokeObjectURL(url);
}

export function parseStockEntryExcel(file: File, kind: StockEntryExcelKind = 'entry') {
  const body = new FormData();
  body.append('file', file);
  return http<StockEntryExcelImport>(`/api/StockEntries/excel-parse?kind=${kind}`, { method: 'POST', body });
}

export type StockCardType = 'Commercial' | 'RawMaterial' | 'SemiFinished' | 'Finished' | 'Service';

export type StockCategoryItem = {
  id: number;
  code: string;
  name: string;
  parentCategoryId: number | null;
  parentName: string;
  cardType: StockCardType;
  unitCode: string;
  canPurchase: boolean;
  canSell: boolean;
  purchaseVatRate: number;
  salesVatRate: number;
  defaultVatRate: number;
  defaultPackagingCost: number;
  defaultCommissionRate: number;
};

export type StockCategoryPayload = {
  code: string;
  name: string;
  parentCategoryId: number | null;
  cardType?: StockCardType | null;
  unitCode?: string | null;
  canPurchase?: boolean | null;
  canSell?: boolean | null;
  purchaseVatRate?: number | null;
  salesVatRate?: number | null;
  defaultVatRate: number;
  defaultPackagingCost: number;
  defaultCommissionRate: number;
};

export type StockCardFormCategory = {
  id: number;
  code: string;
  name: string;
  title: string;
  cardType: StockCardType;
  unitCode: string;
  canPurchase: boolean;
  canSell: boolean;
  purchaseVatRate: number;
  salesVatRate: number;
  defaultVatRate: number;
  defaultPackagingCost: number;
  defaultCommissionRate: number;
  nextCode: string;
};

export type StockCardFormDto = {
  categories: StockCardFormCategory[];
};

export type StockCardListItem = {
  id: number;
  code: string;
  name: string;
  barcode: string | null;
  categoryCode: string;
  parentProductId: number | null;
  color: string | null;
  size: string | null;
  isBundle: boolean;
  onHand: number;
  purchasePrice: number;
  storePrice: number;
  webPrice: number;
  isActive: boolean;
};

export type StockCardComponentDto = {
  stockCardId: number;
  quantity: number;
};

export type StockCardBalanceDto = {
  warehouseCode: string;
  warehouseName: string;
  quantity: number;
  averageUnitCost: number;
};

export type StockCardMovementDto = {
  documentNo: string;
  documentDate: string;
  documentType: string;
  warehouseName: string;
  quantity: number;
  unitCost: number;
};

export type StockCardPurchaseDto = {
  documentNo: string;
  documentDate: string;
  warehouseName: string;
  quantity: number;
  unitCost: number;
};

export type StockCardImageDto = {
  id: number;
  imageUrl: string;
  isCover: boolean;
  displayOrder: number;
};

export type StockCardDetailDto = {
  id: number;
  categoryId: number;
  categoryCode: string;
  categoryName: string;
  code: string;
  name: string;
  barcode: string | null;
  extraBarcodes: string[];
  parentProductId: number | null;
  color: string | null;
  size: string | null;
  isBundle: boolean;
  components: StockCardComponentDto[];
  cardType: StockCardType;
  cardTypeLocked: boolean;
  unitCode: string;
  canPurchase: boolean;
  canSell: boolean;
  vatRate: number;
  purchaseVatRate: number;
  salesVatRate: number;
  criticalStockLevel: number;
  maxStockLevel: number | null;
  description: string | null;
  purchasePrice: number;
  storePrice: number;
  webPrice: number;
  purchaseDiscountRate: number;
  salesDiscountRate: number;
  preferredSupplierId: number | null;
  supplierProductCode: string | null;
  isActive: boolean;
  onHand: number;
  reservedQuantity: number;
  unitCost: number;
  defaultPackagingCost: number;
  defaultCommissionRate: number;
  slug: string | null;
  webDescription: string | null;
  isPublishedOnB2C: boolean;
  balances: StockCardBalanceDto[];
  movements: StockCardMovementDto[];
  purchases: StockCardPurchaseDto[];
  images: StockCardImageDto[];
};

export type SupplierLookupItem = {
  id: number;
  code: string;
  name: string;
};

export function listStockCategories() {
  return http<StockCategoryItem[]>('/api/StockCategories');
}

export function createStockCategory(body: StockCategoryPayload) {
  return http<number>('/api/StockCategories', { method: 'POST', body: JSON.stringify(body) });
}

export function updateStockCategory(id: number, body: StockCategoryPayload) {
  return http(`/api/StockCategories/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function getStockCardForm() {
  return http<StockCardFormDto>('/api/StockCards/form');
}

export function listStockCards() {
  return http<StockCardListItem[]>('/api/StockCards');
}

export function getStockCard(id: number) {
  return http<StockCardDetailDto>(`/api/StockCards/${id}`);
}

export function createStockCard(body: Record<string, unknown>) {
  return http<number>('/api/StockCards', { method: 'POST', body: JSON.stringify(body) });
}

export function updateStockCard(id: number, body: Record<string, unknown>) {
  return http(`/api/StockCards/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function saveStorefrontPrice(id: number, salePrice: number) {
  return http(`/api/StockCards/${id}/storefront-price`, { method: 'PUT', body: JSON.stringify({ salePrice }) });
}

export function addProductImage(id: number, body: FormData | { imageUrl: string; isCover: boolean }) {
  if (body instanceof FormData) {
    return http(`/api/products/${id}/images`, { method: 'POST', body });
  }

  return http(`/api/products/${id}/images`, { method: 'POST', body: JSON.stringify(body) });
}

export function setProductCover(productId: number, imageId: number) {
  return http(`/api/products/${productId}/images/${imageId}/cover`, { method: 'POST' });
}

export function listPriceCategories() {
  return http<StockCategoryItem[]>('/api/categories');
}

export function lookupProducts(query: string) {
  return http<ProductLookupItem[]>(`/api/products/lookup?${query}`);
}

export function getChannelPrices(stockCardId: number) {
  return http<ChannelPriceList>(`/api/products/${stockCardId}/channel-prices`);
}

export function saveChannelPrices(stockCardId: number, body: unknown) {
  return http(`/api/products/${stockCardId}/channel-prices`, { method: 'PUT', body: JSON.stringify(body) });
}

export function getStockLedger(query: string) {
  return http<StockLedgerPage>(`/api/StockLedger?${query}`);
}

export function recordWaste(body: unknown) {
  return http<StockMovementResult>('/api/StockAdjustments/waste', { method: 'POST', body: JSON.stringify(body) });
}

export function recordReturn(body: unknown) {
  return http<StockMovementResult>('/api/StockAdjustments/returns', { method: 'POST', body: JSON.stringify(body) });
}

export function recordCount(body: unknown) {
  return http<StockMovementResult>('/api/StockAdjustments/counts', { method: 'POST', body: JSON.stringify(body) });
}

export function recordCountBatch(body: unknown) {
  return http<StockMovementResult[]>('/api/StockAdjustments/counts/batch', { method: 'POST', body: JSON.stringify(body) });
}

export type Warehouse = { id: number; code: string; name: string };

export function listWarehouses() {
  return http<Warehouse[]>('/api/Warehouses');
}

export function createWarehouse(body: { code: string; name: string }) {
  return http<Warehouse>('/api/Warehouses', { method: 'POST', body: JSON.stringify(body) });
}

export function updateWarehouse(id: number, body: { code: string; name: string }) {
  return http<Warehouse>(`/api/Warehouses/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteWarehouse(id: number) {
  return http(`/api/Warehouses/${id}`, { method: 'DELETE' });
}

export function deleteStockCategory(id: number) {
  return http(`/api/StockCategories/${id}`, { method: 'DELETE' });
}

export function listSuppliers() {
  return http<SupplierLookupItem[]>('/api/Suppliers');
}

