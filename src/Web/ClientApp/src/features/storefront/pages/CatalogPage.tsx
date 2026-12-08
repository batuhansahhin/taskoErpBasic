import { useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import {
  getStorefrontAppearance,
  getStorefrontShipping,
  listStorefrontCategories,
  listStorefrontProducts,
  type StorefrontAppearance,
  type StorefrontCategory,
  type StorefrontProduct,
  type StorefrontShipping,
} from '../api/storefrontApi';
import { readFavorites } from '../favorites';
import { ProductCard } from '../components/ProductCard';

type SortMode = 'featured' | 'price-asc' | 'price-desc' | 'newest';

const pills = [
  { id: 'under250', label: '250 TL Altı' },
  { id: 'under500', label: '500 TL Altı' },
  { id: 'indirim', label: 'İndirimdekiler' },
  { id: 'hediye', label: 'Hediye Setleri' },
];

function isGiftSet(product: StorefrontProduct) {
  return Boolean(product.isBundle) || /hediye set/i.test(product.categoryName) || /^SET/i.test(product.code);
}

function isDiscounted(product: StorefrontProduct) {
  return Number(product.compareAtPrice || 0) > Number(product.salePrice || 0);
}

export function CatalogPage() {
  const [params, setParams] = useSearchParams();
  const [products, setProducts] = useState<StorefrontProduct[] | null>(null);
  const [categories, setCategories] = useState<StorefrontCategory[]>([]);
  const [appearance, setAppearance] = useState<StorefrontAppearance>({ title: 'Vitrin' });
  const [shipping, setShipping] = useState<StorefrontShipping | null>(null);
  const [favorites, setFavorites] = useState(readFavorites);
  const [error, setError] = useState('');
  const [sort, setSort] = useState<SortMode>('featured');

  const query = (params.get('q') || '').trim().toLocaleLowerCase('tr-TR');
  const categoryId = Number(params.get('kategori') || 0);
  const collection = params.get('koleksiyon') || '';
  const pill = params.get('filtre') || '';

  useEffect(() => {
    listStorefrontProducts().then(setProducts).catch(reason => setError(errorText(reason)));
    listStorefrontCategories().then(setCategories).catch(() => setCategories([]));
    getStorefrontAppearance().then(setAppearance).catch(() => setAppearance({ title: 'Vitrin' }));
    getStorefrontShipping().then(setShipping).catch(() => setShipping(null));
  }, []);

  useEffect(() => {
    const refresh = () => setFavorites(readFavorites());
    window.addEventListener('tasko-b2c-favorites', refresh);
    return () => window.removeEventListener('tasko-b2c-favorites', refresh);
  }, []);

  const visible = useMemo(() => {
    if (!products) return [];
    let rows = products.filter(product => {
      const matchesCategory = !categoryId || product.categoryId === categoryId;
      const haystack = `${product.name} ${product.code}`.toLocaleLowerCase('tr-TR');
      const matchesQuery = !query || haystack.includes(query);
      return matchesCategory && matchesQuery;
    });

    if (collection === 'yeni') {
      rows = [...rows]
        .sort((a, b) => Date.parse(b.created || '') - Date.parse(a.created || '') || b.id - a.id)
        .slice(0, Math.min(8, Math.max(4, rows.length)));
    }
    if (collection === 'hediye' || pill === 'hediye') rows = rows.filter(isGiftSet);
    if (collection === 'indirim' || pill === 'indirim') rows = rows.filter(isDiscounted);
    if (collection === 'favoriler') rows = rows.filter(product => favorites.includes(product.slug));
    if (pill === 'under250') rows = rows.filter(product => product.salePrice < 250);
    if (pill === 'under500') rows = rows.filter(product => product.salePrice < 500);

    const sorted = [...rows];
    if (sort === 'price-asc') sorted.sort((a, b) => a.salePrice - b.salePrice);
    if (sort === 'price-desc') sorted.sort((a, b) => b.salePrice - a.salePrice);
    if (sort === 'newest') sorted.sort((a, b) => Date.parse(b.created || '') - Date.parse(a.created || '') || b.id - a.id);
    if (sort === 'featured') {
      sorted.sort((a, b) =>
        Number(b.isFeatured) - Number(a.isFeatured)
        || (a.displayOrder ?? 100) - (b.displayOrder ?? 100)
        || Date.parse(b.created || '') - Date.parse(a.created || ''));
    }
    return sorted;
  }, [products, categoryId, query, collection, pill, favorites, sort]);

  const setFilter = (id: string) => {
    const next = new URLSearchParams(params);
    if (!id || next.get('filtre') === id) next.delete('filtre');
    else next.set('filtre', id);
    setParams(next);
  };

  if (error) return <p role="alert">{error}</p>;
  if (!products) return <p>Ürünler yükleniyor</p>;

  return (
    <section className="store-catalog">
      <div className="store-bubbles" aria-label="Koleksiyonlar">
        <Link className="store-bubble" to="/">
          <span>★</span>
          <em>Tümü</em>
        </Link>
        {categories.map(category => (
          <Link key={category.id} className="store-bubble" to={`/?kategori=${category.id}`}>
            <span>{category.name.slice(0, 1)}</span>
            <em>{category.name}</em>
          </Link>
        ))}
        <Link className="store-bubble" to="/?koleksiyon=yeni">
          <span>Y</span>
          <em>Yeni</em>
        </Link>
        <Link className="store-bubble" to="/?koleksiyon=indirim">
          <span>%</span>
          <em>İndirim</em>
        </Link>
      </div>

      <div className="store-stage">
        <div className="store-stage-hero">
          <p className="store-kicker">{appearance.title || 'Mağaza'}</p>
          <h1 className="text-white">{appearance.heroBannerText || 'Seçilmiş hediyeler, sade bir vitrin.'}</h1>
          <Link to="/?koleksiyon=yeni">Yeni gelenlere bak</Link>
        </div>
        <aside className="store-stage-aside">
          <p className="store-kicker">Fırsat</p>
          <h2>{appearance.announcementText || 'Ücretsiz kargo fırsatını kaçırma.'}</h2>
          {shipping && shipping.freeShippingThreshold > 0 && (
            <p>{moneyLabel(shipping.freeShippingThreshold)} TL ve üzeri siparişlerde kargo bedava.</p>
          )}
          <Link to="/?koleksiyon=indirim">İndirimdekiler</Link>
        </aside>
      </div>

      <div className="store-toolbar">
        <div className="store-pills" aria-label="Hızlı filtreler">
          {pills.map(item => (
            <button
              key={item.id}
              type="button"
              className={pill === item.id ? 'is-active' : undefined}
              onClick={() => setFilter(item.id)}
            >
              {item.label}
            </button>
          ))}
        </div>
        <label className="store-sort">
          Sırala
          <select value={sort} onChange={event => setSort(event.target.value as SortMode)}>
            <option value="featured">Öne çıkanlar</option>
            <option value="newest">Yenilik</option>
            <option value="price-asc">Fiyat artan</option>
            <option value="price-desc">Fiyat azalan</option>
          </select>
        </label>
      </div>

      {visible.length === 0 && <p>Bu seçime uygun yayındaki ürün yok.</p>}
      <div className="store-grid">
        {visible.map(product => (
          <ProductCard
            key={product.id}
            product={product}
            freeShippingThreshold={shipping?.freeShippingThreshold || 0}
          />
        ))}
      </div>
    </section>
  );
}

function moneyLabel(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { maximumFractionDigits: 0 });
}
