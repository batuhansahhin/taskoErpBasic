import { http } from '../../../shared/api/httpClient';

export function getCompanyProfile() {
  return http<any>('/api/Company');
}

export function saveCompanyProfile(body: unknown) {
  return http<any>('/api/Company', { method: 'PUT', body: JSON.stringify(body) });
}
