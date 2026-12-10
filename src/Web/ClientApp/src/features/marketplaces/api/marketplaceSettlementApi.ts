import { http } from '../../../shared/api/httpClient';
import type { MarketplaceOrderStatus, SalesChannel } from '../../../shared/api/enums';

export type MarketplaceSettlementBalance = {
  channel: SalesChannel;
  name: string;
  customerCode: string;
  customerId?: number | null;
  /** Pazaryerinden beklenen, henüz tahsil edilmemiş hakediş (cari bakiyesi). */
  openBalance: number;
};

export type MarketplaceSettlementRow = {
  id: number;
  channel: SalesChannel;
  orderNumber: string;
  orderDate: string;
  documentNo: string;
  status: MarketplaceOrderStatus;
  saleTotal: number;
  deduction: number;
  settlement: number;
};

export type MarketplaceSettlements = {
  balances: MarketplaceSettlementBalance[];
  orders: MarketplaceSettlementRow[];
};

export function getMarketplaceSettlements(channel?: SalesChannel) {
  const query = channel ? `?channel=${encodeURIComponent(channel)}` : '';
  return http<MarketplaceSettlements>(`/api/MarketplaceSettlements${query}`);
}
