import { http } from '../shared/api/httpClient';
import { isBoolean, isNumber, isString, readPreference, readRawPreference, removePreference, writePreference } from '../shared/storage/preferences';

const groupsKey = 'menu.openGroup';
const collapsedKey = 'menu.collapsed';
const seenLogsKey = 'logs.seen';

export function readOpenGroup(): string | null {
  const value = readPreference(groupsKey, '', isString);
  return value || null;
}

export function writeOpenGroup(id: string | null) {
  if (id) writePreference(groupsKey, id);
  else removePreference(groupsKey);
}

export function readCollapsed(): boolean {
  const value = readRawPreference(collapsedKey);
  // Eski anahtar '1'/'0' tutuyordu; taşınınca sayı olarak okunur.
  return isBoolean(value) ? value : value === 1 || value === '1';
}

export function writeCollapsed(collapsed: boolean) {
  writePreference(collapsedKey, collapsed);
}

export function markLogsSeen(ids: number[]) {
  const current = readPreference(seenLogsKey, 0, isNumber);
  const next = ids.reduce((max, id) => Math.max(max, id), current);
  writePreference(seenLogsKey, next);
  window.dispatchEvent(new CustomEvent('tasko-menu-badges'));
}

export async function loadMenuBadges() {
  const [orders, logs] = await Promise.all([
    http<Array<{ id: number }>>('/api/MarketplaceOrders?status=New'),
    http<Array<{ id: number }>>('/api/integration-logs?succeeded=false&take=50'),
  ]);
  const seen = readPreference(seenLogsKey, 0, isNumber);
  return {
    siparisler: orders.length,
    loglar: logs.filter(log => log.id > seen).length,
  };
}
