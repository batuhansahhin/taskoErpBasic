import { useEffect, useState } from 'react';
import { createPortal } from 'react-dom';
import { List, Pencil, Plus } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { errorText } from '../api/httpClient';
import {
  type StockCardFormCategory,
  type StockCardListItem,
  createStockCard,
  getStockCard,
  getStockCardForm,
  listStockCards,
} from '../../features/inventory/api/inventoryApi';
import { EntityLookupModal, productLookupColumns } from './EntityLookupModal';

export type QuickProduct = {
  id: number;
  code: string;
  name: string;
  barcode: string;
};

type ProductLookupActionsProps = {
  id: string;
  value: string;
  selectedId?: number | null;
  onCreated?: (product: QuickProduct) => void;
};

export function ProductLookupActions({ id, value, selectedId, onCreated }: ProductLookupActionsProps) {
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const [pickerOpen, setPickerOpen] = useState(false);
  const [cards, setCards] = useState<StockCardListItem[]>([]);
  const [pickerQuery, setPickerQuery] = useState('');
  const [categories, setCategories] = useState<StockCardFormCategory[]>([]);
  const [categoryId, setCategoryId] = useState('');
  const [name, setName] = useState('');
  const [barcode, setBarcode] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const [host, setHost] = useState<HTMLDivElement | null>(null);

  useEffect(() => {
    const node = document.createElement('div');
    document.body.appendChild(node);
    setHost(node);
    return () => node.remove();
  }, []);

  const term = value.trim();

  const openList = async (seed = term) => {
    setError('');
    try {
      const rows = await listStockCards();
      setCards(rows);
      setPickerQuery(seed);
      setPickerOpen(true);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const choose = (card: StockCardListItem) => {
    setPickerOpen(false);
    onCreated?.({
      id: card.id,
      code: card.code,
      name: card.name,
      barcode: card.barcode || '',
    });
  };

  const openNew = async () => {
    setError('');
    const digits = /^\d+$/.test(term);
    setName(digits ? '' : term);
    setBarcode(digits ? term : '');
    try {
      const form = await getStockCardForm();
      const list = form.categories ?? [];
      const first = list.find(item => item.code === '000') ?? list[0];
      setCategories(list);
      setCategoryId(String(first?.id ?? ''));
      setOpen(true);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const save = async (event: React.FormEvent) => {
    event.preventDefault();
    const category = categories.find(item => String(item.id) === categoryId);
    if (!category || !name.trim()) return;
    setSaving(true);
    setError('');
    try {
      const vat = [1, 10, 20].includes(Number(category.purchaseVatRate)) ? Number(category.purchaseVatRate) : 20;
      const createdId = await createStockCard({
        categoryId: category.id,
        name: name.trim(),
        barcode: barcode.trim(),
        cardType: category.cardType,
        unitCode: category.unitCode,
        canPurchase: category.canPurchase,
        canSell: category.canSell,
        purchaseVatRate: vat,
        salesVatRate: vat,
      });
      const card = await getStockCard(createdId);
      const product = { id: card.id, code: card.code, name: card.name, barcode: card.barcode || barcode.trim() };
      setOpen(false);
      onCreated?.(product);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  return (
    <span className="lookup-actions-wrap">
      <button id={`${id}-list`} type="button" className="inset-icon" title="Ürün Listesinden Seç" aria-label="Ürün Listesinden Seç" onClick={() => openList()}>
        <List size={16} />
      </button>
      {onCreated && (
        <button id={`${id}-new`} type="button" className="inset-icon" title="Hızlı Yeni Ürün Ekle" aria-label="Hızlı Yeni Ürün Ekle" onClick={openNew}>
          <Plus size={16} />
        </button>
      )}
      {selectedId ? (
        <button id={`${id}-open`} type="button" className="inset-icon" title="Seçili Kayda Git" aria-label="Seçili Kayda Git" onClick={() => navigate(`/stok/kartlar?kart=${selectedId}`)}>
          <Pencil size={16} />
        </button>
      ) : null}
      {error && !open && !pickerOpen && <span className="lookup-notice" role="alert">{error}</span>}
      {pickerOpen && (
        <EntityLookupModal
          title="Stok Kartı Seçiniz"
          dialogId={`${id}-picker`}
          titleId={`${id}-picker-title`}
          searchId={`${id}-picker-search`}
          rows={cards}
          columns={productLookupColumns}
          rowKey={card => card.id}
          rowId={card => `${id}-pick-${card.id}`}
          searchText={card => [card.code, card.name, card.barcode].filter(Boolean).join(' ')}
          initialQuery={pickerQuery}
          onClose={() => setPickerOpen(false)}
          onConfirm={choose}
        />
      )}
      {open && host && createPortal(
        <>
          <button type="button" className="drawer-backdrop modal-backdrop" aria-label="Kapat" onClick={() => setOpen(false)} />
          <form className="modal-card" id={`${id}-dialog`} role="dialog" aria-labelledby={`${id}-dialog-title`} onSubmit={save}>
            <h2 id={`${id}-dialog-title`}>Yeni ürün</h2>
            {error && <p role="alert">{error}</p>}
            <label>
              Kategori
              <select id={`${id}-category`} value={categoryId} onChange={event => setCategoryId(event.target.value)} required>
                {categories.map(item => <option key={item.id} value={item.id}>{item.code} — {item.name}</option>)}
              </select>
            </label>
            <label>
              Ad
              <input id={`${id}-name`} value={name} maxLength={200} onChange={event => setName(event.target.value)} required />
            </label>
            <label>
              Barkod
              <input id={`${id}-barcode`} value={barcode} maxLength={32} onChange={event => setBarcode(event.target.value)} />
            </label>
            <div className="drawer-actions">
              <button id={`${id}-save`} type="submit" disabled={saving}>Kaydet</button>
              <button type="button" className="secondary" onClick={() => setOpen(false)}>Vazgeç</button>
            </div>
          </form>
        </>,
        host,
      )}
    </span>
  );
}
