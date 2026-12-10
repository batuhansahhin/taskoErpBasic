import { http } from '../../../shared/api/httpClient';
import type { StockDocumentType } from '../../../shared/api/enums';

/** İade alınabilecek işlenmiş satış (mağaza, vitrin, pazaryeri). */
export type ReturnableSale = {
  id: number;
  documentNo: string;
  documentType: StockDocumentType;
  documentDate: string;
  channel: string;
  orderNumber: string | null;
  customerName: string;
  total: number;
};

export type SaleReturnLine = {
  stockCardId: number;
  code: string;
  name: string;
  isService: boolean;
  sold: number;
  returned: number;
  remaining: number;
  unitPrice: number;
};

export type SaleReturnSource = {
  saleDocumentId: number;
  documentNo: string;
  documentType: StockDocumentType;
  documentDate: string;
  warehouseId: number;
  orderNumber: string | null;
  customerName: string | null;
  chargedTotal: number;
  creditedSoFar: number;
  lines: SaleReturnLine[];
};

export type CreateSaleReturnBody = {
  saleDocumentId: number;
  warehouseId: number | null;
  documentDate: string;
  isDamaged: boolean;
  note: string | null;
  lines: { stockCardId: number; quantity: number }[];
};

export type SaleReturnResult = {
  documentId: number;
  documentNo: string;
  credit: number;
  commissionRefund: number;
};

export function listReturnableSales(search: string) {
  const query = search.trim() ? `?search=${encodeURIComponent(search.trim())}` : '';
  return http<ReturnableSale[]>(`/api/SaleReturns/sales${query}`);
}

export function getSaleReturnSource(saleDocumentId: number) {
  return http<SaleReturnSource>(`/api/SaleReturns/sales/${saleDocumentId}`);
}

export function createSaleReturn(body: CreateSaleReturnBody) {
  return http<SaleReturnResult>('/api/SaleReturns', { method: 'POST', body: JSON.stringify(body) });
}
