import { http } from '../shared/api/httpClient';
import { readMigratedLocalStorage } from '../shared/utils/localStorageMigrate';

const groupsKey = 'tasko-menu-open';
const collapsedKey = 'tasko-menu-collapsed';
const seenLogsKey = 'tasko-log-seen';

export function readOpenGroup(): string | null {
  const value = readMigratedLocalStorage(groupsKey);
  return value || null;
}

export function writeOpenGroup(id: string | null) {
  if (id) localStorage.setItem(groupsKey, id);
  else localStorage.removeItem(groupsKey);
}

export function readCollapsed(): boolean {
  return readMigratedLocalStorage(collapsedKey) === '1';
}

export function writeCollapsed(collapsed: boolean) {
  localStorage.setItem(collapsedKey, collapsed ? '1' : '0');
}

export function markLogsSeen(ids: number[]) {
  const current = Number(readMigratedLocalStorage(seenLogsKey) || 0);
  const next = ids.reduce((max, id) => Math.max(max, id), current);
  localStorage.setItem(seenLogsKey, String(next));
  window.dispatchEvent(new CustomEvent('tasko-menu-badges'));
}

export async function loadMenuBadges() {
  const [orders, logs] = await Promise.all([
    http<Array<{ id: number }>>('/api/MarketplaceOrders?status=New'),
    http<Array<{ id: number }>>('/api/integration-logs?succeeded=false&take=50'),
  ]);
  const seen = Number(readMigratedLocalStorage(seenLogsKey) || 0);
  return {
    siparisler: orders.length,
    loglar: logs.filter(log => log.id > seen).length,
  };
}
