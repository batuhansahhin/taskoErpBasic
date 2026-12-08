import { Heart } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import { getStorefrontProduct, type StorefrontProductDetail } from '../api/storefrontApi';
import { useStorefrontCart } from '../cart/StorefrontCart';
import { GiftPlaceholder } from '../components/GiftPlaceholder';
import { PriceTag, discountPercent } from '../components/PriceTag';
import { ProductCard } from '../components/ProductCard';
import { StockBadge, stockState } from '../components/StockBadge';
import { isFavorite, toggleFavorite } from '../favorites';

function variantLabel(name: string, color: string, size: string) {
  const extra = [color, size].filter(Boolean).join(' / ');
  return extra ? `${name} · ${extra}` : name;
}

export function ProductPage() {
  const { slug = '' } = useParams();
  const cart = useStorefrontCart();
  const [product, setProduct] = useState<StorefrontProductDetail | null>(null);
  const [error, setError] = useState('');
  const [photo, setPhoto] = useState(0);
  const [quantity, setQuantity] = useState(1);
  const [saved, setSaved] = useState(false);

  useEffect(() => {
    setProduct(null);
    setError('');
    setPhoto(0);
    setQuantity(1);
    setSaved(isFavorite(slug));
    getStorefrontProduct(slug)
      .then(setProduct)
      .catch(reason => setError(errorText(reason)));
  }, [slug]);

  useEffect(() => {
    const refresh = () => setSaved(isFavorite(slug));
    window.addEventListener('tasko-b2c-favorites', refresh);
    return () => window.removeEventListener('tasko-b2c-favorites', refresh);
  }, [slug]);

  if (error) return <p role="alert">{error}</p>;
  if (!product) return <p>Ürün yükleniyor</p>;

  const images = product.images.length
    ? product.images
    : product.coverImageUrl
      ? [{ imageUrl: product.coverImageUrl, displayOrder: 1, isCover: true }]
      : [];
  const selected = images[photo] ?? images[0];
  const unavailable = stockState(product.quantity).kind === 'out';
  const max = Math.max(product.quantity, 0);
  const percent = discountPercent(product.salePrice, product.compareAtPrice);
  const freeShip = (product.freeShippingThreshold ?? 0) > 0 && product.salePrice >= (product.freeShippingThreshold ?? 0);
  const similar = product.similarProducts ?? [];

  return (
    <>
      <article className="store-detail">
        <div className="store-gallery">
          {selected
            ? <img src={selected.imageUrl} alt={product.name} />
            : <GiftPlaceholder />}
          {images.length > 1 && (
            <div className="store-thumbs">
              {images.map((image, index) => (
                <button key={`${image.imageUrl}-${index}`} type="button" aria-pressed={index === photo} onClick={() => setPhoto(index)}>
                  <img src={image.imageUrl} alt="" />
                </button>
              ))}
            </div>
          )}
        </div>
        <div>
          <p className="store-kicker">{product.categoryName}</p>
          <div className="store-detail-title">
            <h1>{product.name}</h1>
            <button
              type="button"
              className={saved ? 'store-fav is-on' : 'store-fav'}
              aria-label={saved ? 'Favorilerden çıkar' : 'Favoriye ekle'}
              aria-pressed={saved}
              onClick={() => { void toggleFavorite(product.slug); }}
            >
              <Heart size={18} fill={saved ? 'currentColor' : 'none'} aria-hidden="true" />
            </button>
          </div>
          <p className="store-sku">Ürün kodu: {product.code}</p>
          <div className="store-detail-badges">
            {percent > 0 && <span className="store-card-badge store-card-sale">%{percent}</span>}
            {product.campaignName && <span className="store-card-badge store-card-campaign">{product.campaignName}</span>}
            {freeShip && <span className="store-card-badge store-card-ship">Ücretsiz Kargo</span>}
          </div>
          <PriceTag salePrice={product.salePrice} compareAtPrice={product.compareAtPrice} />
          <StockBadge quantity={product.quantity} />
          {product.webDescription && <p className="store-description">{product.webDescription}</p>}
          {product.variants.length > 0 && (
            <div className="store-variants">
              <span>Varyantlar</span>
              {product.variants.map(variant => (
                <Link key={variant.id} to={`/urun/${variant.slug}`}>
                  {variantLabel(variant.name, variant.color, variant.size)}
                </Link>
              ))}
            </div>
          )}
          <form
            className="store-buy"
            onSubmit={event => {
              event.preventDefault();
              cart.add({
                slug: product.slug,
                name: product.name,
                salePrice: product.salePrice,
                stock: product.quantity,
                coverImageUrl: product.coverImageUrl || selected?.imageUrl,
                quantity,
              });
            }}
          >
            <div className="store-qty">
              <button type="button" aria-label="Adedi azalt" disabled={unavailable || quantity <= 1} onClick={() => setQuantity(current => Math.max(1, current - 1))}>−</button>
              <span aria-live="polite">{quantity}</span>
              <button type="button" aria-label="Adedi artır" disabled={unavailable || quantity >= max} onClick={() => setQuantity(current => Math.min(max || 1, current + 1))}>+</button>
            </div>
            <button className="store-add" type="submit" disabled={unavailable || quantity > max}>Sepete ekle</button>
          </form>
        </div>
      </article>
      {similar.length > 0 && (
        <section className="store-similar">
          <h2>Benzer ürünler</h2>
          <div className="store-grid">
            {similar.map(item => (
              <ProductCard key={item.id} product={item} freeShippingThreshold={product.freeShippingThreshold ?? 0} />
            ))}
          </div>
        </section>
      )}
    </>
  );
}
