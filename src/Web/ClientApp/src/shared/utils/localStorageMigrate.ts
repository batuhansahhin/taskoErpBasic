/** One-time migrate localStorage from legacy erplite-* keys to tasko-*. */
export function readMigratedLocalStorage(key: string): string | null {
  const current = localStorage.getItem(key);
  if (current !== null) return current;

  if (!key.startsWith('tasko-')) return null;

  const legacyKey = `erplite-${key.slice('tasko-'.length)}`;
  const legacy = localStorage.getItem(legacyKey);
  if (legacy === null) return null;

  localStorage.setItem(key, legacy);
  localStorage.removeItem(legacyKey);
  return legacy;
}
