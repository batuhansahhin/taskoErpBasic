import { isStringArray, readPreference, writePreference } from '../shared/storage/preferences';

const preferenceName = 'favorites';

export function readFavorites(): string[] {
  return readPreference(preferenceName, [], isStringArray);
}

export function writeFavorites(paths: string[]) {
  writePreference(preferenceName, paths);
  window.dispatchEvent(new CustomEvent('tasko-favorites'));
}

export function toggleFavorite(path: string) {
  const current = readFavorites();
  writeFavorites(current.includes(path) ? current.filter(item => item !== path) : [...current, path]);
}
