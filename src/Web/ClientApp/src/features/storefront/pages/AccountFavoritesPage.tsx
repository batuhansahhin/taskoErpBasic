import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import { readStorefrontSession } from '../api/storefrontAccountApi';
import type { StorefrontProduct } from '../api/storefrontApi';
import { ProductCard } from '../components/ProductCard';
import { loadFavoriteProducts, readFavorites, syncFavoritesAfterAuth } from '../favorites';

export function AccountFavoritesPage() {
  const session = readStorefrontSession();
  const [products, setProducts] = useState<StorefrontProduct[]>([]);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    if (!session) {
      setLoading(false);
      return;
    }
    setLoading(true);
    syncFavoritesAfterAuth()
      .then(() => loadFavoriteProducts())
      .then(setProducts)
      .catch(reason => setError(errorText(reason)))
      .finally(() => setLoading(false));
  }, [session?.accessToken]);

  if (!session) {
    return (
      <section className="store-account">
        <h1>Favorilerim</h1>
        <p>Favorilerinizi cihazlar arasında görmek için giriş yapın.</p>
        <p>Bu cihazda {readFavorites().length} favori kayıtlı.</p>
        <Link to="/giris">Giriş Yap</Link>
      </section>
    );
  }

  return (
    <section className="store-account">
      <h1>Favorilerim</h1>
      {error && <p role="alert">{error}</p>}
      {loading && <p>Favoriler yükleniyor</p>}
      {!loading && products.length === 0 && <p>Henüz favori ürün yok.</p>}
      {!loading && products.length > 0 && (
        <div className="store-grid">
          {products.map(product => (
            <ProductCard key={product.id} product={product} />
          ))}
        </div>
      )}
      <p><Link to="/">Vitrine dön</Link></p>
    </section>
  );
}
