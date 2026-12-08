import { http } from '../../../shared/api/httpClient';

export type CampaignTarget = {
  stockCardId?: number | null;
  stockCardCode?: string | null;
  stockCardName?: string | null;
  categoryId?: number | null;
  categoryCode?: string | null;
  categoryName?: string | null;
};

export type Campaign = {
  id: number;
  name: string;
  channelScope: 'B2COnly' | 'PosOnly' | 'All';
  discountType: 'Percentage' | 'FixedAmount' | 'BuyXPayY' | 'CartThreshold';
  discountValue: number;
  buyQuantity?: number | null;
  payQuantity?: number | null;
  minCartAmount?: number | null;
  targetMode: 'SelectedProducts' | 'SelectedCategories' | 'NewArrivals' | 'SlowMovingStock';
  startsAt: string;
  endsAt: string;
  isActive: boolean;
  targets: CampaignTarget[];
};

export type CampaignHelperProduct = {
  stockCardId: number;
  code: string;
  name: string;
  onHand: number;
};

export type CampaignInput = Omit<Campaign, 'id' | 'targets'> & {
  targets: { stockCardId?: number | null; categoryId?: number | null }[];
};

export function listCampaigns() {
  return http<Campaign[]>('/api/Campaigns');
}

export function createCampaign(body: CampaignInput) {
  return http<Campaign>('/api/Campaigns', { method: 'POST', body: JSON.stringify(body) });
}

export function updateCampaign(id: number, body: CampaignInput) {
  return http<Campaign>(`/api/Campaigns/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteCampaign(id: number) {
  return http(`/api/Campaigns/${id}`, { method: 'DELETE' });
}

export function listSlowMovingProducts(minStock = 10) {
  return http<CampaignHelperProduct[]>(`/api/Campaigns/helpers/slow-moving?minStock=${minStock}`);
}

export function listNewArrivalProducts(days = 15) {
  return http<CampaignHelperProduct[]>(`/api/Campaigns/helpers/new-arrivals?days=${days}`);
}
