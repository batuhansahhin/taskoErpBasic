import { readMigratedLocalStorage } from '../../shared/utils/localStorageMigrate';
import {
  addStorefrontFavorite,
  listStorefrontFavorites,
  mergeStorefrontFavorites,
  readStorefrontSession,
  removeStorefrontFavorite,
} from './api/storefrontAccountApi';
import type { StorefrontProduct } from './api/storefrontApi';

const storageKey = 'tasko-b2c-favorites';

export function readFavorites(): string[] {
  try {
    const parsed = JSON.parse(readMigratedLocalStorage(storageKey) || '[]');
    return Array.isArray(parsed) ? parsed.filter(item => typeof item === 'string') : [];
  } catch {
    return [];
  }
}

export function writeFavorites(slugs: string[]) {
  localStorage.setItem(storageKey, JSON.stringify(slugs));
  window.dispatchEvent(new CustomEvent('tasko-b2c-favorites'));
}

function applyServerProducts(products: StorefrontProduct[]) {
  writeFavorites(products.map(item => item.slug).filter(Boolean));
  return products;
}

export function isFavorite(slug: string) {
  return readFavorites().includes(slug);
}

export async function toggleFavorite(slug: string) {
  const session = readStorefrontSession();
  if (!session) {
    const current = readFavorites();
    writeFavorites(current.includes(slug) ? current.filter(item => item !== slug) : [...current, slug]);
    return;
  }

  if (isFavorite(slug)) {
    applyServerProducts(await removeStorefrontFavorite(slug));
  } else {
    applyServerProducts(await addStorefrontFavorite(slug));
  }
}

export async function syncFavoritesAfterAuth() {
  const session = readStorefrontSession();
  if (!session) return readFavorites();
  const local = readFavorites();
  const products = local.length > 0
    ? await mergeStorefrontFavorites(local)
    : await listStorefrontFavorites();
  applyServerProducts(products);
  return readFavorites();
}

export async function loadFavoriteProducts() {
  const session = readStorefrontSession();
  if (session) {
    return applyServerProducts(await listStorefrontFavorites());
  }
  return [];
}
