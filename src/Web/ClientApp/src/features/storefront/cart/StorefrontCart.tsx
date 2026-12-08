import { createContext, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { readRawPreference, writePreference } from '../../../shared/storage/preferences';

export type CartLine = {
  slug: string;
  name: string;
  salePrice: number;
  quantity: number;
  stock: number;
  coverImageUrl?: string | null;
};

type CartContextValue = {
  lines: CartLine[];
  count: number;
  total: number;
  open: boolean;
  setOpen: (open: boolean) => void;
  wantGiftPackage: boolean;
  setWantGiftPackage: (value: boolean) => void;
  giftNote: string;
  setGiftNote: (value: string) => void;
  add: (line: Omit<CartLine, 'quantity'> & { quantity?: number }) => void;
  setQuantity: (slug: string, quantity: number) => void;
  remove: (slug: string) => void;
  clear: () => void;
};

const cartPreference = 'storefront.cart';
const giftPreference = 'storefront.gift';
const CartContext = createContext<CartContextValue | null>(null);

function readCart(): CartLine[] {
  const parsed = readRawPreference(cartPreference);
  if (!Array.isArray(parsed)) return [];
  return parsed.filter((line): line is CartLine =>
    typeof line === 'object' && line !== null
    && typeof (line as CartLine).slug === 'string' && (line as CartLine).slug !== ''
    && typeof (line as CartLine).quantity === 'number' && (line as CartLine).quantity > 0);
}

function readGift() {
  const value = readRawPreference(giftPreference);
  const parsed = (typeof value === 'object' && value !== null ? value : {}) as { wantGiftPackage?: unknown; giftNote?: unknown };
  return {
    wantGiftPackage: Boolean(parsed.wantGiftPackage),
    giftNote: typeof parsed.giftNote === 'string' ? parsed.giftNote : '',
  };
}

export function StorefrontCartProvider({ children }: { children: ReactNode }) {
  const [lines, setLines] = useState<CartLine[]>(readCart);
  const [open, setOpen] = useState(false);
  const [wantGiftPackage, setWantGiftPackage] = useState(() => readGift().wantGiftPackage);
  const [giftNote, setGiftNote] = useState(() => readGift().giftNote);

  useEffect(() => {
    writePreference(cartPreference, lines);
  }, [lines]);

  useEffect(() => {
    writePreference(giftPreference, { wantGiftPackage, giftNote });
  }, [wantGiftPackage, giftNote]);

  const value = useMemo<CartContextValue>(() => ({
    lines,
    count: lines.reduce((sum, line) => sum + line.quantity, 0),
    total: lines.reduce((sum, line) => sum + line.quantity * Number(line.salePrice || 0), 0),
    open,
    setOpen,
    wantGiftPackage,
    setWantGiftPackage,
    giftNote,
    setGiftNote,
    add(line) {
      const requested = line.quantity ?? 1;
      if (line.stock <= 0 || requested <= 0) return;
      setLines(current => {
        const existing = current.find(item => item.slug === line.slug);
        const nextQuantity = Math.min((existing?.quantity ?? 0) + requested, line.stock);
        const next = { ...line, quantity: nextQuantity };
        return existing
          ? current.map(item => item.slug === line.slug ? next : item)
          : [...current, next];
      });
      setOpen(true);
    },
    setQuantity(slug, quantity) {
      setLines(current => current.flatMap(item => {
        if (item.slug !== slug) return [item];
        const next = Math.min(quantity, item.stock);
        return next > 0 ? [{ ...item, quantity: next }] : [];
      }));
    },
    remove(slug) {
      setLines(current => current.filter(item => item.slug !== slug));
    },
    clear() {
      setLines([]);
      setWantGiftPackage(false);
      setGiftNote('');
    },
  }), [lines, open, wantGiftPackage, giftNote]);

  return <CartContext.Provider value={value}>{children}</CartContext.Provider>;
}

export function useStorefrontCart() {
  const value = useContext(CartContext);
  if (!value) throw new Error('Sepet yalnızca vitrin içinde kullanılabilir.');
  return value;
}
