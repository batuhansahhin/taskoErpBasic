import { http } from '../../../shared/api/httpClient';
import type { DocumentStatus, PaymentMethod } from '../../../shared/api/enums';

/** Mağaza satışında kullanılabilen ödeme tipleri (havale satışta yok). */
export type StoreSalePaymentMethod = Extract<PaymentMethod, 'Cash' | 'Card' | 'Credit'>;

export type StoreSaleListItem = {
  id: number;
  documentNo: string;
  documentDate: string;
  status: DocumentStatus;
  warehouseName: string;
  customerName: string;
  isRetailCustomer: boolean;
  lineCount: number;
  total: number;
  vatTotal: number;
  cashAmount: number;
  cardAmount: number;
  creditAmount: number;
};

export type StoreSaleLine = {
  stockCardId: number;
  code: string;
  name: string;
  unitCode: string;
  isService: boolean;
  quantity: number;
  unitPrice: number;
  vatRate: number;
  vatAmount: number;
  lineTotal: number;
  note?: string | null;
};

export type StoreSalePayment = {
  method: StoreSalePaymentMethod;
  amount: number;
  cashAccountId?: number | null;
  bankAccountId?: number | null;
  accountName?: string | null;
};

export type StoreSaleDetail = {
  id: number;
  documentNo: string;
  documentDate: string;
  status: DocumentStatus;
  warehouseId: number;
  /** Perakende Müşteri ise boş. */
  customerId?: number | null;
  customerName: string;
  isRetailCustomer: boolean;
  description?: string | null;
  total: number;
  vatTotal: number;
  lines: StoreSaleLine[];
  payments: StoreSalePayment[];
  collectionDocumentNos: string[];
};

export type StoreSaleItem = {
  stockCardId: number;
  code: string;
  name: string;
  barcode?: string | null;
  unitCode: string;
  isService: boolean;
  unitPrice: number;
  vatRate: number;
  available?: number | null;
  exactMatch: boolean;
};

export type StoreSaleOption = { id: number; code: string; name: string };

export type StoreSaleForm = {
  warehouses: StoreSaleOption[];
  cashAccounts: StoreSaleOption[];
  bankAccounts: StoreSaleOption[];
  customers: StoreSaleOption[];
  defaultWarehouseId?: number | null;
  defaultCashAccountId?: number | null;
  defaultBankAccountId?: number | null;
};

export type StoreSaleInput = {
  documentDate: string;
  warehouseId: number;
  customerId: number | null;
  description: string | null;
  lines: { stockCardId: number; quantity: number; unitPrice: number | null; note: string | null }[];
  payments: { method: StoreSalePaymentMethod; amount: number; cashAccountId: number | null; bankAccountId: number | null }[];
  complete: boolean;
};

export type StoreSaleSaved = { id: number; documentNo: string; posted: boolean };

export function listStoreSales() {
  return http<StoreSaleListItem[]>('/api/StoreSales');
}

export function getStoreSaleForm() {
  return http<StoreSaleForm>('/api/StoreSales/form');
}

export function searchStoreSaleItems(term: string, warehouseId: number | null) {
  const params = new URLSearchParams({ term });
  if (warehouseId) params.set('warehouseId', String(warehouseId));
  return http<StoreSaleItem[]>(`/api/StoreSales/items?${params.toString()}`);
}

export function getStoreSale(id: number) {
  return http<StoreSaleDetail>(`/api/StoreSales/${id}`);
}

export function createStoreSale(body: StoreSaleInput) {
  return http<StoreSaleSaved>('/api/StoreSales', { method: 'POST', body: JSON.stringify(body) });
}

export function updateStoreSale(id: number, body: StoreSaleInput) {
  return http<StoreSaleSaved>(`/api/StoreSales/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function postStoreSale(id: number) {
  return http<void>(`/api/StoreSales/${id}/post`, { method: 'POST' });
}

export function deleteStoreSale(id: number) {
  return http<void>(`/api/StoreSales/${id}`, { method: 'DELETE' });
}
