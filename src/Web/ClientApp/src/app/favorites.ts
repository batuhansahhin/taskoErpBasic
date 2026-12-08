import { readMigratedLocalStorage } from '../shared/utils/localStorageMigrate';
import { menuFooter, navigation, type NavItem } from './navigation';

const storageKey = 'tasko-favorites';

export type FavoritePage = { to: string; title: string; icon?: string };

export function pages(isDev: boolean): FavoritePage[] {
  const rows: FavoritePage[] = [];
  const walk = (nodes: NavItem[]) => {
    nodes.forEach(node => {
      if (node.to) rows.push({ to: node.to, title: node.title, icon: node.icon });
      if (node.children) walk(node.children);
    });
  };
  walk(navigation(isDev));
  walk(menuFooter());
  return rows;
}

export function pageFor(pathname: string, isDev: boolean) {
  return pages(isDev).find(page => page.to === pathname);
}

export function readFavorites(): string[] {
  try {
    const parsed = JSON.parse(readMigratedLocalStorage(storageKey) || '[]');
    return Array.isArray(parsed) ? parsed.filter(item => typeof item === 'string') : [];
  } catch {
    return [];
  }
}

export function writeFavorites(paths: string[]) {
  localStorage.setItem(storageKey, JSON.stringify(paths));
  window.dispatchEvent(new CustomEvent('tasko-favorites'));
}

export function toggleFavorite(path: string) {
  const current = readFavorites();
  writeFavorites(current.includes(path) ? current.filter(item => item !== path) : [...current, path]);
}
