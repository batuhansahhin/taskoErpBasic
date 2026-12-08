export const PANEL_BASE = '/panel';

export type AppSurface = 'storefront' | 'panel' | 'b2b';

/** Join PANEL_BASE with a panel-relative path (e.g. '/stok/kartlar' → '/panel/stok/kartlar'). */
export function panelPath(path = '/'): string {
  const clean = path.startsWith('/') ? path : `/${path}`;
  if (clean === '/') return PANEL_BASE;
  return `${PANEL_BASE}${clean}`;
}

/** Storefront path helper (root catalog is '/'). */
export function storePath(path = '/'): string {
  if (!path || path === '/') return '/';
  return path.startsWith('/') ? path : `/${path}`;
}

const STOREFRONT_PREFIXES = [
  '/urun',
  '/odeme',
  '/siparis-takip',
  '/siparis/',
  '/giris',
  '/hesabim',
  '/bilgi',
];

export function isStorefrontPath(pathname: string): boolean {
  if (pathname === '/') return true;
  return STOREFRONT_PREFIXES.some(prefix =>
    prefix.endsWith('/') ? pathname.startsWith(prefix) : pathname === prefix || pathname.startsWith(`${prefix}/`));
}

export function isPanelPath(pathname: string): boolean {
  return pathname === PANEL_BASE || pathname.startsWith(`${PANEL_BASE}/`);
}

export function isPanelAuthPath(pathname: string): boolean {
  return pathname === panelPath('/login') || pathname === panelPath('/register');
}

export function isB2BPath(pathname: string): boolean {
  return pathname === '/bayi' || pathname.startsWith('/bayi/');
}

/** True when ERP chrome (NavMenu + SideMenu) should be hidden. */
export function isBareShellPath(pathname: string): boolean {
  return isStorefrontPath(pathname) || isB2BPath(pathname) || isPanelAuthPath(pathname);
}

/**
 * Host-based surface stub for a future shop./erp. split.
 * Path mode remains the source of truth until DNS/proxy is wired.
 */
export function resolveSurface(hostname: string, pathname: string): AppSurface {
  const host = hostname.toLowerCase();
  if (host.startsWith('erp.') || host.startsWith('panel.')) return 'panel';
  if (host.startsWith('shop.') || host.startsWith('magaza.') || host.startsWith('www.')) return 'storefront';
  if (isB2BPath(pathname)) return 'b2b';
  if (isPanelPath(pathname)) return 'panel';
  return 'storefront';
}

/** Strip legacy /magaza prefix → storefront path. */
export function fromLegacyMagaza(pathname: string): string {
  if (pathname === '/magaza') return '/';
  if (pathname.startsWith('/magaza/')) {
    const rest = pathname.slice('/magaza'.length);
    return rest || '/';
  }
  return pathname;
}

/** Map a legacy (pre-/panel) ERP path onto /panel/... */
export function toPanelFromLegacy(pathname: string): string | null {
  if (isPanelPath(pathname) || isStorefrontPath(pathname) || isB2BPath(pathname)) return null;
  if (pathname === '/login' || pathname === '/register') return panelPath(pathname);
  const legacyRoots = ['/firma', '/stok', '/pazaryeri', '/finans', '/b2c', '/raporlar', '/ayarlar'];
  if (legacyRoots.some(root => pathname === root || pathname.startsWith(`${root}/`))) {
    return panelPath(pathname);
  }
  return null;
}
