import { http } from '../../../shared/api/httpClient';

export type DashboardCriticalStock = {
  stockCardId: number;
  name: string;
  barcode: string | null;
  quantity: number;
  unitCost: number;
};

export type DashboardDeadStock = {
  stockCardId: number;
  name: string;
  barcode: string | null;
  quantity: number;
  shelfCost: number;
};

export type DashboardCreditCustomer = {
  customerId: number;
  name: string;
  phone: string | null;
  balance: number;
};

export type OwnerDashboardDto = {
  marketplaceRevenue: number;
  b2CRevenue?: number;
  b2cRevenue?: number;
  realNetProfit: number;
  channelDeductions: number;
  totalCredit: number;
  criticalStocks: DashboardCriticalStock[];
  deadStocks: DashboardDeadStock[];
  topCreditCustomers: DashboardCreditCustomer[];
};

export function getOwnerDashboard() {
  return http<OwnerDashboardDto>('/api/Dashboard');
}
