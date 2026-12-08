import { money } from '../../../shared/utils/formatters';

export function discountPercent(salePrice: number, compareAtPrice?: number | null) {
  const compare = Number(compareAtPrice || 0);
  const sale = Number(salePrice || 0);
  if (compare <= sale || sale <= 0) return 0;
  return Math.max(1, Math.round(((compare - sale) / compare) * 100));
}

export function PriceTag({ salePrice, compareAtPrice }: { salePrice: number; compareAtPrice?: number | null }) {
  const percent = discountPercent(salePrice, compareAtPrice);
  return (
    <p className="store-price">
      {percent > 0 && <s>{money(compareAtPrice)} TL</s>}
      <strong>{money(salePrice)} TL</strong>
      {percent > 0 && <span className="store-discount">%{percent}</span>}
    </p>
  );
}
