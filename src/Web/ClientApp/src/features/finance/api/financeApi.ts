import { http } from '../../../shared/api/httpClient';

export function listParties(resource: string) {
  return http<any[]>(`/api/${resource}`);
}

export function getPartyForm(resource: string) {
  return http<any>(`/api/${resource}/form`);
}

export function saveParty(resource: string, body: unknown, id?: number) {
  return http(id ? `/api/${resource}/${id}` : `/api/${resource}`, {
    method: id ? 'PUT' : 'POST',
    body: JSON.stringify(body),
  });
}

export function getSupplier(id: number) {
  return http<any>(`/api/Suppliers/${id}`);
}

export function updateSupplier(id: number, body: unknown) {
  return http(`/api/Suppliers/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteSupplier(id: number) {
  return http(`/api/Suppliers/${id}`, { method: 'DELETE' });
}

export function getCustomer(id: number) {
  return http<any>(`/api/Customers/${id}`);
}

export function collectFromCustomer(id: number, body: unknown) {
  return http<any>(`/api/Customers/${id}/collections`, { method: 'POST', body: JSON.stringify(body) });
}

export function paySupplier(id: number, body: unknown) {
  return http<any>(`/api/Suppliers/${id}/payments`, { method: 'POST', body: JSON.stringify(body) });
}

export function recordSupplierOpeningBalance(id: number, body: unknown) {
  return http<any>(`/api/Suppliers/${id}/opening-balance`, { method: 'POST', body: JSON.stringify(body) });
}

export function updateCustomer(id: number, body: unknown) {
  return http(`/api/Customers/${id}`, { method: 'PUT', body: JSON.stringify(body) });
}

export function deleteCustomer(id: number) {
  return http(`/api/Customers/${id}`, { method: 'DELETE' });
}

export function saveCustomerDealer(id: number, body: unknown) {
  return http(`/api/Customers/${id}/dealer`, { method: 'PUT', body: JSON.stringify(body) });
}

export function recordOpeningBalance(id: number, body: unknown) {
  return http<any>(`/api/Customers/${id}/opening-balance`, { method: 'POST', body: JSON.stringify(body) });
}

export function listCustomers() {
  return http<any[]>('/api/Customers');
}

export function listEArchivePool(invoiced: boolean) {
  return http<any[]>(`/api/e-archive-invoices?invoiced=${invoiced ? 'true' : 'false'}`);
}

export function issueEArchiveInvoices(body: unknown) {
  return http<any>('/api/e-archive-invoices', { method: 'POST', body: JSON.stringify(body) });
}

export function listEArchiveCredentials() {
  return http<any[]>('/api/e-archive-invoices/credentials');
}

export function saveEArchiveCredential(body: unknown) {
  return http('/api/e-archive-invoices/credentials', { method: 'PUT', body: JSON.stringify(body) });
}

export function getCashClose(date: string) {
  return http<any>(`/api/cash-closes?date=${date}`);
}

export function listCashCloseHistory(from: string, to: string) {
  return http<any[]>(`/api/cash-closes/history?from=${from}&to=${to}`);
}

export function closeCashDay(body: unknown) {
  return http<any>('/api/cash-closes', { method: 'PUT', body: JSON.stringify(body) });
}
