import { Heart, Search, ShoppingBag, UserRound } from 'lucide-react';
import { useEffect, useMemo, useState, type FormEvent, type ReactNode } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { errorText } from '../../shared/api/httpClient';
import { money } from '../../shared/utils/formatters';
import {
  getStorefrontAppearance,
  getStorefrontShipping,
  listStorefrontCategories,
  listStorefrontProducts,
  type StorefrontAppearance,
  type StorefrontCategory,
  type StorefrontProduct,
  type StorefrontShipping,
} from './api/storefrontApi';
import { logoutStorefrontCustomer, readStorefrontSession, type StorefrontSession } from './api/storefrontAccountApi';
import { StorefrontCartProvider, useStorefrontCart } from './cart/StorefrontCart';
import { readFavorites, syncFavoritesAfterAuth } from './favorites';

const collections = [
  { id: 'tumu', label: 'Tümü', query: {} },
  { id: 'yeni', label: 'Yeni Gelenler', query: { koleksiyon: 'yeni' } },
  { id: 'hediye', label: 'Hediye Setleri', query: { koleksiyon: 'hediye' } },
  { id: 'indirim', label: 'İndirimdekiler', query: { koleksiyon: 'indirim' } },
];

function StorefrontFrame({ children }: { children: ReactNode }) {
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const cart = useStorefrontCart();
  const [categories, setCategories] = useState<StorefrontCategory[]>([]);
  const [products, setProducts] = useState<StorefrontProduct[]>([]);
  const [shipping, setShipping] = useState<StorefrontShipping | null>(null);
  const [appearance, setAppearance] = useState<StorefrontAppearance>({ title: 'Mağaza' });
  const [query, setQuery] = useState(params.get('q') || '');
  const [menuOpen, setMenuOpen] = useState(false);
  const [accountOpen, setAccountOpen] = useState(false);
  const [favorites, setFavorites] = useState(readFavorites);
  const [session, setSession] = useState<StorefrontSession | null>(() => readStorefrontSession());

  useEffect(() => {
    listStorefrontCategories().then(setCategories).catch(() => setCategories([]));
    listStorefrontProducts().then(setProducts).catch(() => setProducts([]));
    getStorefrontShipping().then(setShipping).catch(() => setShipping(null));
    getStorefrontAppearance().then(setAppearance).catch(() => setAppearance({ title: 'Mağaza' }));
    if (readStorefrontSession()) {
      syncFavoritesAfterAuth().then(() => setFavorites(readFavorites())).catch(() => undefined);
    }
  }, []);

  useEffect(() => {
    const refresh = () => setFavorites(readFavorites());
    window.addEventListener('tasko-b2c-favorites', refresh);
    return () => window.removeEventListener('tasko-b2c-favorites', refresh);
  }, []);

  useEffect(() => {
    const refresh = () => setSession(readStorefrontSession());
    window.addEventListener('tasko-b2c-customer', refresh);
    return () => window.removeEventListener('tasko-b2c-customer', refresh);
  }, []);

  useEffect(() => {
    setQuery(params.get('q') || '');
  }, [params]);

  const suggestions = useMemo(() => {
    const needle = query.trim().toLocaleLowerCase('tr-TR');
    if (needle.length < 2) return [];
    return products
      .filter(product => `${product.name} ${product.code}`.toLocaleLowerCase('tr-TR').includes(needle))
      .slice(0, 6);
  }, [products, query]);

  const search = (event: FormEvent) => {
    event.preventDefault();
    const next = new URLSearchParams();
    if (query.trim()) next.set('q', query.trim());
    navigate(`/${next.size ? `?${next}` : ''}`);
    setMenuOpen(false);
  };

  const activeCollection = params.get('koleksiyon') || 'tumu';

  const primary = appearance.primaryColor?.trim() || undefined;

  return (
    <div
      className="storefront"
      data-coreui-theme="light"
      style={primary ? {
        ['--store-accent' as string]: primary,
        ['--store-accent-soft' as string]: `color-mix(in srgb, ${primary} 16%, white)`,
      } : undefined}
    >
      {appearance.announcementText && <div className="store-announce">{appearance.announcementText}</div>}
      <header className="store-chrome">
        <div className="store-chrome-row">
          <Link className="store-brand" to="/">
            {appearance.logoUrl
              ? <img className="store-logo" src={appearance.logoUrl} alt={appearance.title || 'Mağaza'} />
              : (appearance.title || 'Mağaza')}
          </Link>
          <div className="store-cat-wrap">
            <button type="button" className="store-cat-toggle" aria-expanded={menuOpen} onClick={() => setMenuOpen(open => !open)}>
              Kategoriler
            </button>
            {menuOpen && (
              <div className="store-cat-menu" role="menu">
                <Link to="/" onClick={() => setMenuOpen(false)}>Tüm ürünler</Link>
                {categories.map(category => (
                  <Link key={category.id} to={`/?kategori=${category.id}`} onClick={() => setMenuOpen(false)}>
                    {category.name}
                  </Link>
                ))}
              </div>
            )}
          </div>
          <form className="store-search" onSubmit={search}>
            <Search size={16} aria-hidden="true" />
            <input
              id="store-search"
              name="q"
              value={query}
              placeholder="Ürün, hediye veya koleksiyon ara"
              aria-label="Ürün ara"
              autoComplete="off"
              onChange={event => setQuery(event.target.value)}
            />
            {suggestions.length > 0 && (
              <ul className="store-search-suggest" role="listbox">
                {suggestions.map(product => (
                  <li key={product.id}>
                    <Link to={`/urun/${product.slug}`} onClick={() => setQuery('')}>
                      {product.name}
                      <span>{money(product.salePrice)} TL</span>
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </form>
          <nav className="store-actions" aria-label="Hızlı işlemler">
            <Link className="store-action" to={session ? '/hesabim/favoriler' : '/?koleksiyon=favoriler'} title="Favorilerim">
              <Heart size={18} aria-hidden="true" />
              <span>Favorilerim</span>
              {favorites.length > 0 && <em>{favorites.length}</em>}
            </Link>
            <Link className="store-action" to="/siparis-takip">Sipariş Takip</Link>
            <div className="store-account-menu">
              {session ? (
                <>
                  <button type="button" className="store-action" aria-expanded={accountOpen} onClick={() => setAccountOpen(open => !open)}>
                    <UserRound size={18} aria-hidden="true" />
                    <span>Hesabım</span>
                  </button>
                  {accountOpen && (
                    <div className="store-account-dropdown" role="menu">
                      <strong>{session.fullName}</strong>
                      <Link to="/hesabim/siparislerim" onClick={() => setAccountOpen(false)}>Siparişlerim</Link>
                      <Link to="/hesabim/favoriler" onClick={() => setAccountOpen(false)}>Favorilerim</Link>
                      <Link to="/hesabim/adreslerim" onClick={() => setAccountOpen(false)}>Adreslerim</Link>
                      <Link to="/hesabim/profil" onClick={() => setAccountOpen(false)}>Profil</Link>
                      <button
                        type="button"
                        className="store-link-button"
                        onClick={() => {
                          logoutStorefrontCustomer();
                          setAccountOpen(false);
                          navigate('/');
                        }}
                      >
                        Çıkış yap
                      </button>
                    </div>
                  )}
                </>
              ) : (
                <Link className="store-action" to="/giris">
                  <UserRound size={18} aria-hidden="true" />
                  <span>Giriş Yap / Üye Ol</span>
                </Link>
              )}
            </div>
            <button type="button" className="store-cart-button" onClick={() => cart.setOpen(true)}>
              <ShoppingBag size={18} aria-hidden="true" />
              Sepetim
              <span className="store-cart-count">{cart.count}</span>
            </button>
          </nav>
        </div>
        <nav className="store-collections" aria-label="Koleksiyonlar">
          {collections.map(item => {
            const next = new URLSearchParams(item.query as Record<string, string>);
            const href = `/${next.size ? `?${next}` : ''}`;
            const active = item.id === 'tumu' ? !params.get('koleksiyon') : activeCollection === item.id;
            return (
              <Link key={item.id} className={active ? 'is-active' : undefined} to={href}>
                {item.label}
              </Link>
            );
          })}
        </nav>
      </header>

      <main>{children}</main>

      <footer className="store-footer">
        <div>
          <strong>{appearance.title || appearance.companyName || 'Mağaza'}</strong>
          {appearance.contactAddress && <p>{appearance.contactAddress}</p>}
          {(appearance.contactPhone || appearance.contactEmail) && (
            <p>
              {[appearance.contactPhone, appearance.contactEmail].filter(Boolean).join(' · ')}
            </p>
          )}
          {(appearance.taxOffice || appearance.taxNumber) && (
            <p>
              {[appearance.taxOffice && `VD: ${appearance.taxOffice}`, appearance.taxNumber && `VKN: ${appearance.taxNumber}`]
                .filter(Boolean)
                .join(' · ')}
            </p>
          )}
        </div>
        <nav aria-label="Kurumsal">
          <Link to="/bilgi/hakkimizda">Hakkımızda</Link>
          <Link to="/siparis-takip">Sipariş Takip</Link>
          <Link to="/bilgi/teslimat-iade">Teslimat & İade</Link>
          <Link to="/bilgi/mesafeli-satis">Mesafeli Satış</Link>
          <Link to="/bilgi/kvkk">KVKK</Link>
        </nav>
      </footer>

      {cart.open && (
        <div className="store-drawer-root">
          <button type="button" className="store-drawer-backdrop" aria-label="Sepeti kapat" onClick={() => cart.setOpen(false)} />
          <aside className="store-drawer" role="dialog" aria-label="Sepet">
            <header>
              <h2>Sepetim</h2>
              <button type="button" className="secondary" onClick={() => cart.setOpen(false)}>Kapat</button>
            </header>
            {cart.lines.length === 0 && <p>Sepetiniz boş.</p>}
            <ul>
              {cart.lines.map(line => (
                <li key={line.slug}>
                  {line.coverImageUrl && <img src={line.coverImageUrl} alt="" />}
                  <div>
                    <strong>{line.name}</strong>
                    <span>{money(line.salePrice)} TL</span>
                    <label>
                      Adet
                      <input
                        type="number"
                        min="1"
                        max={line.stock}
                        step="1"
                        value={line.quantity}
                        onChange={event => cart.setQuantity(line.slug, Number(event.target.value))}
                      />
                    </label>
                    <button type="button" className="secondary" onClick={() => cart.remove(line.slug)}>Çıkar</button>
                  </div>
                </li>
              ))}
            </ul>
            <div className="store-gift">
              <label>
                <input
                  type="checkbox"
                  checked={cart.wantGiftPackage}
                  onChange={event => cart.setWantGiftPackage(event.target.checked)}
                />
                Hediye paketi istiyorum
              </label>
              {cart.wantGiftPackage && (
                <label>
                  Hediye notu
                  <textarea
                    maxLength={120}
                    rows={3}
                    value={cart.giftNote}
                    placeholder="Kartınıza yazılacak kısa not"
                    onChange={event => cart.setGiftNote(event.target.value)}
                  />
                </label>
              )}
            </div>
            <footer>
              {shipping && shipping.freeShippingThreshold > 0 && (
                <div className="store-shipping">
                  <div className="store-shipping-bar" aria-hidden="true">
                    <span style={{ width: `${Math.min(100, (cart.total / shipping.freeShippingThreshold) * 100)}%` }} />
                  </div>
                  <p>
                    {cart.total >= shipping.freeShippingThreshold
                      ? 'Ücretsiz kargo'
                      : `Ücretsiz kargoya ${money(shipping.freeShippingThreshold - cart.total)} TL kaldı`}
                  </p>
                </div>
              )}
              <strong>Toplam {money(cart.total)} TL</strong>
              <Link to="/odeme" onClick={() => cart.setOpen(false)}>Ödemeye geç</Link>
            </footer>
          </aside>
        </div>
      )}
    </div>
  );
}

export function StorefrontLayout({ children }: { children: ReactNode }) {
  return (
    <StorefrontCartProvider>
      <StorefrontFrame>{children}</StorefrontFrame>
    </StorefrontCartProvider>
  );
}

export function storefrontError(error: unknown) {
  const text = errorText(error);
  if (/stok/i.test(text)) return text;
  return text || 'Sipariş tamamlanamadı.';
}
