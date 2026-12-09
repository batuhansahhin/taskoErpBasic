import { type Dispatch, type SetStateAction, useCallback, useEffect, useState } from 'react';

/**
 * Tek localStorage yardımcısı. Her değer `tasko:v1:<ad>` anahtarında JSON olarak tutulur.
 * Şema değişirse sürüm artırılır; eski anahtarlar `legacyKeys` ile ilk okumada taşınır.
 */
const VERSION = 'v1';
const PREFIX = `tasko:${VERSION}:`;

export type PreferenceGuard<T> = (value: unknown) => value is T;

export const isString: PreferenceGuard<string> = (value): value is string => typeof value === 'string';
export const isBoolean: PreferenceGuard<boolean> = (value): value is boolean => typeof value === 'boolean';
export const isNumber: PreferenceGuard<number> = (value): value is number => typeof value === 'number' && Number.isFinite(value);
export const isStringArray: PreferenceGuard<string[]> = (value): value is string[] =>
  Array.isArray(value) && value.every(item => typeof item === 'string');

export function oneOf<T extends string>(...allowed: readonly T[]): PreferenceGuard<T> {
  return (value): value is T => typeof value === 'string' && (allowed as readonly string[]).includes(value);
}

/** Yeni ad → eski anahtarlar (öncelik sırasıyla). Eski değer JSON değilse ham metin olarak alınır. */
const legacyKeys: Record<string, readonly string[]> = {
  theme: ['picoColorScheme'],
  favorites: ['tasko-favorites', 'erplite-favorites'],
  'menu.openGroup': ['tasko-menu-open', 'erplite-menu-open'],
  'menu.collapsed': ['tasko-menu-collapsed', 'erplite-menu-collapsed'],
  'logs.seen': ['tasko-log-seen', 'erplite-log-seen'],
  'b2b.session': ['tasko-b2b-session', 'erplite-b2b-session'],
  'storefront.session': ['tasko-b2c-customer', 'erplite-b2c-customer'],
  'storefront.cart': ['tasko-b2c-cart', 'erplite-b2c-cart'],
  'storefront.gift': ['tasko-b2c-gift', 'erplite-b2c-gift'],
  'storefront.favorites': ['tasko-b2c-favorites', 'erplite-b2c-favorites'],
  'form.displayMode': ['tasko_form_display_mode'],
};

function storage(): Storage | null {
  try {
    return typeof window === 'undefined' ? null : window.localStorage;
  } catch {
    return null;
  }
}

function legacyFor(name: string): readonly string[] {
  if (name.startsWith('cols.')) return [`tasko.${name}`];
  return legacyKeys[name] ?? [];
}

function decode(raw: string): unknown {
  try {
    return JSON.parse(raw);
  } catch {
    return raw;
  }
}

function migrate(name: string, store: Storage): string | null {
  for (const key of legacyFor(name)) {
    const raw = store.getItem(key);
    if (raw === null) continue;
    const value = JSON.stringify(decode(raw));
    store.setItem(PREFIX + name, value);
    legacyFor(name).forEach(old => store.removeItem(old));
    return value;
  }
  return null;
}

/** Ham değer (eski anahtar varsa taşınmış hali). Tip denetimini çağıran yapar. */
export function readRawPreference(name: string): unknown {
  const store = storage();
  if (!store) return undefined;
  const raw = store.getItem(PREFIX + name) ?? migrate(name, store);
  return raw === null ? undefined : decode(raw);
}

export function readPreference<T>(name: string, fallback: T, guard: PreferenceGuard<T>): T {
  const value = readRawPreference(name);
  return guard(value) ? value : fallback;
}

export function writePreference<T>(name: string, value: T) {
  try {
    storage()?.setItem(PREFIX + name, JSON.stringify(value));
  } catch {
    // Depolama kotası dolu veya kapalı: tercih yalnız bu oturumda kalır.
  }
}

export function removePreference(name: string) {
  const store = storage();
  if (!store) return;
  store.removeItem(PREFIX + name);
  legacyFor(name).forEach(old => store.removeItem(old));
}

/** Sayfa yenilemede korunan state. `name` değişirse yeni anahtardan yeniden okunur. */
export function usePreference<T>(name: string, fallback: T, guard: PreferenceGuard<T>): [T, Dispatch<SetStateAction<T>>, () => void] {
  const [value, setValue] = useState<T>(() => readPreference(name, fallback, guard));

  useEffect(() => {
    setValue(readPreference(name, fallback, guard));
    // fallback ve guard çağıranda sabit kabul edilir; yalnız anahtar değişimi yeniden okur.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [name]);

  const update: Dispatch<SetStateAction<T>> = useCallback(next => {
    setValue(current => {
      const resolved = typeof next === 'function' ? (next as (previous: T) => T)(current) : next;
      writePreference(name, resolved);
      return resolved;
    });
  }, [name]);

  const reset = useCallback(() => {
    removePreference(name);
    setValue(fallback);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [name]);

  return [value, update, reset];
}
