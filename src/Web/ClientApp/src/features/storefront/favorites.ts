import { isStringArray, readPreference, writePreference } from '../../shared/storage/preferences';
import {
  addStorefrontFavorite,
  listStorefrontFavorites,
  mergeStorefrontFavorites,
  readStorefrontSession,
  removeStorefrontFavorite,
} from './api/storefrontAccountApi';
import type { StorefrontProduct } from './api/storefrontApi';

const preferenceName = 'storefront.favorites';

export function readFavorites(): string[] {
  return readPreference(preferenceName, [], isStringArray);
}

export function writeFavorites(slugs: string[]) {
  writePreference(preferenceName, slugs);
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
