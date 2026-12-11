import { http } from '../../../shared/api/httpClient';

export const STAFF_ROLES = ['Administrator', 'StockClerk', 'Finance', 'B2CManager'] as const;

export type StaffRole = (typeof STAFF_ROLES)[number];

export const BLOOD_TYPES = ['A Rh (+)', 'A Rh (-)', 'B Rh (+)', 'B Rh (-)', 'AB Rh (+)', 'AB Rh (-)', '0 Rh (+)', '0 Rh (-)'] as const;

export type StaffMember = {
  id: string;
  profileId: number | null;
  email: string;
  firstName: string;
  lastName: string;
  phone: string | null;
  title: string | null;
  address: string | null;
  bloodType: string | null;
  emergencyContactName: string | null;
  emergencyContactPhone: string | null;
  startDate: string | null;
  endDate: string | null;
  roles: string[];
  isActive: boolean;
  isSelf: boolean;
  createdAt: string | null;
  updatedAt: string | null;
};

export type StaffInput = {
  firstName: string;
  lastName: string;
  email: string;
  phone: string | null;
  title: string | null;
  address: string | null;
  bloodType: string | null;
  emergencyContactName: string | null;
  emergencyContactPhone: string | null;
  startDate: string | null;
  roles: string[];
};

export type StaffUpdate = StaffInput & {
  isActive: boolean;
  endDate: string | null;
};

export type CreatedStaff = {
  member: StaffMember;
  /** Tek kullanımlık ilk giriş kodu; yalnız bu yanıtta gelir. */
  temporaryPassword: string;
};

export function listStaff() {
  return http<StaffMember[]>('/api/Staff');
}

export function createStaff(body: StaffInput) {
  return http<CreatedStaff>('/api/Staff', { method: 'POST', body: JSON.stringify(body) });
}

export function updateStaff(id: string, body: StaffUpdate) {
  return http<StaffMember>(`/api/Staff/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function setStaffPassword(id: string, password: string) {
  return http<null>(`/api/Staff/${encodeURIComponent(id)}/password`, { method: 'POST', body: JSON.stringify({ password }) });
}

export function deleteStaff(id: string) {
  return http<null>(`/api/Staff/${encodeURIComponent(id)}`, { method: 'DELETE' });
}
