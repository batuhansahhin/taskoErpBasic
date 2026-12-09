import { http } from '../../../shared/api/httpClient';

export type CompanySeries = {
  key: string;
  title: string;
  prefix: string;
  digits: number;
  nextNumber: string;
};

export type CompanyProfile = {
  name: string;
  taxNumber?: string | null;
  quantityPrecision: number;
  pricePrecision: number;
  /** false: fiyatlar KDV dahil (varsayılan), true: KDV hariç. */
  pricesExcludeVat: boolean;
  b2CShippingFee: number;
  b2CFreeShippingThreshold: number;
  b2CBankAccountInfo?: string | null;
  series: CompanySeries[];
};

export function getCompanyProfile() {
  return http<CompanyProfile>('/api/Company');
}

export function saveCompanyProfile(body: unknown) {
  return http<CompanyProfile>('/api/Company', { method: 'PUT', body: JSON.stringify(body) });
}
