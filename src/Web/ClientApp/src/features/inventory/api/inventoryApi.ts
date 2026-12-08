import { http } from '../../../shared/api/httpClient';

export function getStockEntryLookups() {
  return http<any>('/api/StockEntries/lookups');
}

export function listStockEntries(documentType: string) {
  return http<any[]>(`/api/StockEntries?documentType=${documentType}`);
}

export function getStockEntry(id: number) {
  return http<any>(`/api/StockEntries/${id}`);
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

export async function downloadOpeningTemplate() {
  const response = await fetch('/api/StockEntries/opening-template', { credentials: 'include' });
  if (!response.ok) throw new Error('Şablon indirilemedi.');
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = 'devir-sablonu.xlsx';
  link.click();
  URL.revokeObjectURL(url);
}

export function importOpeningStock(file: File, warehouseId: number, documentDate: string, dryRun: boolean) {
  const body = new FormData();
  body.append('file', file);
  return http<any>(`/api/StockEntries/opening-import?warehouseId=${warehouseId}&documentDate=${documentDate}&dryRun=${dryRun}`, { method: 'POST', body });
}

export type StockCardType = 'Commercial' | 'RawMaterial' | 'SemiFinished' | 'Finished';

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
  storePrice: number;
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
  purchaseUnitPrice: number;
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
  b2CSalePrice?: number;
  b2cSalePrice?: number;
  isPublishedOnB2B: boolean;
  b2bWholesalePrice?: number;
  b2BWholesalePrice?: number;
  b2bMinOrderQuantity?: number;
  b2BMinOrderQuantity?: number;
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
  return http<any[]>('/api/categories');
}

export function lookupProducts(query: string) {
  return http<any[]>(`/api/products/lookup?${query}`);
}

export function getChannelPrices(stockCardId: number) {
  return http<any>(`/api/products/${stockCardId}/channel-prices`);
}

export function saveChannelPrices(stockCardId: number, body: unknown) {
  return http(`/api/products/${stockCardId}/channel-prices`, { method: 'PUT', body: JSON.stringify(body) });
}

export function getStockLedger(query: string) {
  return http<any>(`/api/StockLedger?${query}`);
}

export function recordWaste(body: unknown) {
  return http<any>('/api/StockAdjustments/waste', { method: 'POST', body: JSON.stringify(body) });
}

export function recordReturn(body: unknown) {
  return http<any>('/api/StockAdjustments/returns', { method: 'POST', body: JSON.stringify(body) });
}

export function recordCount(body: unknown) {
  return http<any>('/api/StockAdjustments/counts', { method: 'POST', body: JSON.stringify(body) });
}

export function recordCountBatch(body: unknown) {
  return http<any[]>('/api/StockAdjustments/counts/batch', { method: 'POST', body: JSON.stringify(body) });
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

export type PriceKind = 'Purchase' | 'Sales';

export type PriceListSummaryDto = {
  id: number;
  code: string;
  name: string;
  kind: PriceKind;
  currencyCode: string;
  validFrom: string | null;
  validTo: string | null;
  isActive: boolean;
  itemCount: number;
  description: string | null;
};

export type PriceListItemDto = {
  id: number;
  stockCardId: number;
  stockCardCode: string;
  stockCardName: string;
  unitCode: string;
  unitPrice: number;
  discountRate: number;
};

export type PriceListDetailDto = {
  id: number;
  code: string;
  name: string;
  kind: PriceKind;
  currencyCode: string;
  validFrom: string | null;
  validTo: string | null;
  isActive: boolean;
  description: string | null;
  items: PriceListItemDto[];
};

export type PriceListItemPayload = {
  stockCardId: number;
  unitPrice: number;
  discountRate: number;
};

export function listPriceLists(kind: PriceKind) {
  return http<PriceListSummaryDto[]>(`/api/PriceLists?kind=${kind}`);
}

export function getPriceList(id: number) {
  return http<PriceListDetailDto>(`/api/PriceLists/${id}`);
}

export function createPriceList(body: {
  code: string;
  name: string;
  kind: PriceKind;
  validFrom: string | null;
  validTo: string | null;
  isActive: boolean;
  description: string | null;
  items: PriceListItemPayload[];
}) {
  return http<number>('/api/PriceLists', { method: 'POST', body: JSON.stringify(body) });
}

export function updatePriceList(
  id: number,
  body: {
    name: string;
    validFrom: string | null;
    validTo: string | null;
    isActive: boolean;
    description: string | null;
    items: PriceListItemPayload[];
  },
) {
  return http(`/api/PriceLists/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function copyPriceList(
  id: number,
  body: {
    newCode: string;
    newName: string;
    adjustmentPercent: number;
    validFrom: string | null;
    validTo: string | null;
  },
) {
  return http<number>(`/api/PriceLists/${id}/copy`, { method: 'POST', body: JSON.stringify(body) });
}

export function deletePriceList(id: number) {
  return http(`/api/PriceLists/${id}`, { method: 'DELETE' });
}
