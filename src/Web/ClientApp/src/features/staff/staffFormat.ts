import type { StaffMember } from './api/staffApi';

export const roleLabels: Record<string, string> = {
  Administrator: 'Yönetici',
  StockClerk: 'Stok',
  Finance: 'Finans',
  B2CManager: 'B2C',
};

export const roleDescriptions: Record<string, string> = {
  Administrator: 'Tüm modüller, firma ayarları, personel ve sistem kayıtları',
  StockClerk: 'Stok kartları, depolar, giriş fişleri, sayım, iade ve stok raporları',
  Finance: 'Cari kartlar, kasa, banka, masraf, finans fişleri, e-fatura ve finans raporları',
  B2CManager: 'Vitrin kataloğu, kampanyalar, siparişler ve pazaryeri yönetimi',
};

/** 05321234567 → 0(532) 123 45 67; farklı uzunlukta rakamlar olduğu gibi gösterilir. */
export function formatPhone(phone: string | null) {
  if (!phone) return '';
  const digits = phone.replace(/\D/g, '');
  const local = digits.length === 10 ? `0${digits}` : digits;
  if (local.length !== 11) return phone;
  return `${local[0]}(${local.slice(1, 4)}) ${local.slice(4, 7)} ${local.slice(7, 9)} ${local.slice(9)}`;
}

export function formatDate(value: string | null) {
  if (!value) return '';
  const date = /^\d{4}-\d{2}-\d{2}$/.test(value) ? new Date(`${value}T00:00:00`) : new Date(value);
  return date.toLocaleDateString('tr-TR', { timeZone: 'Europe/Istanbul' });
}

export function fullName(member: StaffMember) {
  return `${member.firstName} ${member.lastName}`.trim() || member.email;
}

export function initials(member: StaffMember) {
  const letters = [member.firstName, member.lastName].map(part => part.trim().charAt(0)).join('');
  return (letters || member.email.charAt(0)).toLocaleUpperCase('tr-TR');
}
