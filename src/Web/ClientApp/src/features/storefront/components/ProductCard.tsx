import { Heart } from 'lucide-react';
import { Link } from 'react-router-dom';
import { isFavorite, toggleFavorite } from '../favorites';
import { useStorefrontCart } from '../cart/StorefrontCart';
import type { StorefrontProduct } from '../api/storefrontApi';
import { GiftPlaceholder } from './GiftPlaceholder';
import { PriceTag, discountPercent } from './PriceTag';
import { StockBadge, stockState } from './StockBadge';
import { useEffect, useState } from 'react';

export function ProductCard({
  product,
  freeShippingThreshold = 0,
}: {
  product: StorefrontProduct;
  freeShippingThreshold?: number;
}) {
  const cart = useStorefrontCart();
  const [saved, setSaved] = useState(isFavorite(product.slug));
  const unavailable = stockState(product.quantity).kind === 'out';
  const percent = discountPercent(product.salePrice, product.compareAtPrice);
  const freeShip = freeShippingThreshold > 0 && product.salePrice >= freeShippingThreshold;

  useEffect(() => {
    const refresh = () => setSaved(isFavorite(product.slug));
    window.addEventListener('tasko-b2c-favorites', refresh);
    return () => window.removeEventListener('tasko-b2c-favorites', refresh);
  }, [product.slug]);

  return (
    <article className="store-card">
      <div className="store-card-media">
        <Link to={`/urun/${product.slug}`} className="store-card-photo">
          {product.coverImageUrl ? (
            <>
              <img className="store-card-photo-main" src={product.coverImageUrl} alt="" />
              {product.hoverImageUrl && <img className="store-card-photo-hover" src={product.hoverImageUrl} alt="" />}
            </>
          ) : (
            <GiftPlaceholder />
          )}
        </Link>
        <button
          type="button"
          className={saved ? 'store-fav is-on' : 'store-fav'}
          aria-label={saved ? 'Favorilerden çıkar' : 'Favoriye ekle'}
          aria-pressed={saved}
          onClick={() => { void toggleFavorite(product.slug); }}
        >
          <Heart size={16} fill={saved ? 'currentColor' : 'none'} aria-hidden="true" />
        </button>
        {percent > 0 && <span className="store-card-badge store-card-sale">%{percent}</span>}
        {product.campaignName && <span className="store-card-badge store-card-campaign">{product.campaignName}</span>}
        {freeShip && <span className="store-card-badge store-card-ship">Ücretsiz Kargo</span>}
      </div>
      <Link to={`/urun/${product.slug}`}>
        <p className="store-card-cat">{product.categoryName}</p>
        <h2>{product.name}</h2>
      </Link>
      <PriceTag salePrice={product.salePrice} compareAtPrice={product.compareAtPrice} />
      <StockBadge quantity={product.quantity} />
      <button
        type="button"
        disabled={unavailable}
        onClick={() => cart.add({
          slug: product.slug,
          name: product.name,
          salePrice: product.salePrice,
          stock: product.quantity,
          coverImageUrl: product.coverImageUrl,
        })}
      >
        {unavailable ? 'Tükendi' : 'Sepete ekle'}
      </button>
    </article>
  );
}
