import { http } from '../../../shared/api/httpClient';

export type StaffMe = {
  email: string;
  roles: string[];
  mustChangePassword: boolean;
};

export type UserInfo = {
  email: string;
  isEmailConfirmed: boolean;
};

const credentials = (email: string, password: string) => JSON.stringify({ email, password });

export function getUserInfo() {
  return http<UserInfo>('/api/Users/manage/info');
}

export function login(email: string, password: string) {
  return http<null>('/api/Users/login?useCookies=true', { method: 'POST', body: credentials(email, password) });
}

export function changeOwnPassword(currentPassword: string, newPassword: string) {
  return http<null>('/api/Staff/me/password', { method: 'POST', body: JSON.stringify({ currentPassword, newPassword }) });
}

export function logout() {
  return http<null>('/api/Users/logout', { method: 'POST', body: '{}' });
}

export async function getStaffMe(): Promise<StaffMe> {
  try {
    const me = await http<Partial<StaffMe> | null>('/api/Staff/me');
    return { email: me?.email ?? '', roles: Array.isArray(me?.roles) ? me.roles : [], mustChangePassword: me?.mustChangePassword === true };
  } catch {
    return { email: '', roles: [], mustChangePassword: false };
  }
}
