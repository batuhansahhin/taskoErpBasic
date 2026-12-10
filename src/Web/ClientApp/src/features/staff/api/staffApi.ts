import { http } from '../../../shared/api/httpClient';

export type StaffUser = {
  id: string;
  email: string;
  roles: string[];
};

export type NewStaffUser = {
  email: string;
  temporaryPassword: string;
  roles: string[];
};

export function listStaff() {
  return http<StaffUser[]>('/api/Staff');
}

export function createStaff(body: NewStaffUser) {
  return http<StaffUser>('/api/Staff', { method: 'POST', body: JSON.stringify(body) });
}

export function setStaffRoles(id: string, roles: string[]) {
  return http<null>(`/api/Staff/${id}/roles`, { method: 'PUT', body: JSON.stringify({ roles }) });
}

export function resetStaffPassword(id: string, temporaryPassword: string) {
  return http<null>(`/api/Staff/${id}/password`, { method: 'POST', body: JSON.stringify({ temporaryPassword }) });
}
