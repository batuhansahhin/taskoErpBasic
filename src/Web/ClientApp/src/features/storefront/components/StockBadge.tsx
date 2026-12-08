export function stockState(quantity: number) {
  const onHand = Number(quantity || 0);
  if (onHand <= 0) return { kind: 'out' as const, label: 'Tükendi' };
  if (onHand < 3) {
    const text = Number.isInteger(onHand) ? String(onHand) : onHand.toLocaleString('tr-TR', { maximumFractionDigits: 2 });
    return { kind: 'low' as const, label: `Son ${text} adet` };
  }
  return { kind: 'ok' as const, label: '' };
}

export function StockBadge({ quantity }: { quantity: number }) {
  const state = stockState(quantity);
  if (!state.label) return null;
  return <span className={`store-badge store-badge-${state.kind}`}>{state.label}</span>;
}
