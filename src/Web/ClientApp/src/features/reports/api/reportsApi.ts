import { http } from '../../../shared/api/httpClient';

export type StockExtract = {
  code: string;
  name: string;
  openingBalance: number;
  closingBalance: number;
  lines: {
    documentDate: string;
    documentNo: string;
    documentTitle: string;
    warehouseName: string;
    inQuantity: number;
    outQuantity: number;
    unitCost: number;
    balance: number;
  }[];
};

export type InventoryReport = {
  totalValue: number;
  items: { code: string; name: string; barcode?: string | null; onHand: number; unitCost: number; inventoryValue: number }[];
};

export type ProfitReport = {
  quantitySold: number;
  netSales: number;
  costOfGoods: number;
  marketplaceDeduction: number;
  netProfit: number;
  items: { code: string; name: string; quantitySold: number; netSales: number; costOfGoods: number; marketplaceDeduction: number; netProfit: number }[];
};

export type CustomerBalanceReport = {
  debit: number;
  credit: number;
  balance: number;
  items: { customerId: number; code: string; name: string; debit: number; credit: number; balance: number }[];
};

export type CustomerExtract = {
  code: string;
  name: string;
  openingBalance: number;
  closingBalance: number;
  lines: { transactionDate: string; documentNo: string; entryTitle: string; debit: number; credit: number; balance: number }[];
};

function query(params: Record<string, string | number | undefined>) {
  const search = new URLSearchParams();
  Object.entries(params).forEach(([key, value]) => {
    if (value !== undefined && value !== '') search.set(key, String(value));
  });
  const text = search.toString();
  return text ? `?${text}` : '';
}

export function getStockExtract(stockCardId: number, from: string, to: string) {
  return http<StockExtract>(`/api/Reports/stock-extract${query({ stockCardId, from, to })}`);
}

export function getInventoryReport() {
  return http<InventoryReport>('/api/Reports/inventory');
}

export type SalesChannelGroup = 'All' | 'Store' | 'Marketplace' | 'B2C';

export function getSalesProfit(from: string, to: string, channel: SalesChannelGroup = 'All') {
  return http<ProfitReport>(`/api/Reports/sales-profit${query({ from, to, channel: channel === 'All' ? undefined : channel })}`);
}

export function getCustomerBalances() {
  return http<CustomerBalanceReport>('/api/Reports/customer-balances');
}

export function getCustomerExtract(customerId: number, from: string, to: string) {
  return http<CustomerExtract>(`/api/Reports/customer-extract${query({ customerId, from, to })}`);
}

export type SupplierBalanceReport = {
  debit: number;
  credit: number;
  balance: number;
  items: { supplierId: number; code: string; name: string; debit: number; credit: number; balance: number }[];
};

export type SupplierExtract = {
  code: string;
  name: string;
  openingBalance: number;
  closingBalance: number;
  lines: { transactionDate: string; documentNo: string; entryTitle: string; debit: number; credit: number; balance: number }[];
};

export function getSupplierBalances() {
  return http<SupplierBalanceReport>('/api/Reports/supplier-balances');
}

export function getSupplierExtract(supplierId: number, from: string, to: string) {
  return http<SupplierExtract>(`/api/Reports/supplier-extract${query({ supplierId, from, to })}`);
}

export async function downloadReport(path: string, fileName: string) {
  const response = await fetch(path, { credentials: 'include' });
  if (!response.ok) throw new Error('Rapor indirilemedi.');
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}
