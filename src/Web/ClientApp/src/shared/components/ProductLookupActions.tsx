import { type FormEvent, useState } from 'react';
import { CAlert, CButton, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { List, Pencil, Plus } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { InsetIconButton } from './AdornedSelect';
import { ErpQuickModal } from './coreui/ErpQuickModal';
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

  const save = async (event: FormEvent) => {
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
    <>
      <InsetIconButton id={`${id}-list`} label="Ürün Listesinden Seç" onClick={() => openList()}>
        <List size={15} aria-hidden="true" />
      </InsetIconButton>
      {onCreated && (
        <InsetIconButton id={`${id}-new`} label="Hızlı Yeni Ürün Ekle" onClick={openNew}>
          <Plus size={15} aria-hidden="true" />
        </InsetIconButton>
      )}
      {selectedId ? (
        <InsetIconButton id={`${id}-open`} label="Seçili Kayda Git" onClick={() => navigate(`${panelPath('/stok/kartlar')}?kart=${selectedId}`)}>
          <Pencil size={15} aria-hidden="true" />
        </InsetIconButton>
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
      <ErpQuickModal
        visible={open}
        size="sm"
        title="Hızlı Yeni Ürün"
        onClose={() => setOpen(false)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setOpen(false)}>Vazgeç</CButton>
            <CButton id={`${id}-save`} type="submit" form={`${id}-dialog`} size="sm" color="primary" disabled={saving || !name.trim()}>Kaydet</CButton>
          </>
        )}
      >
        <form id={`${id}-dialog`} className="d-flex flex-column gap-3 tasko-calm-form" onSubmit={save}>
          {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}
          <div>
            <CFormLabel htmlFor={`${id}-category`}>Kategori</CFormLabel>
            <CFormSelect id={`${id}-category`} size="sm" value={categoryId} onChange={event => setCategoryId(event.target.value)} required>
              {categories.map(item => <option key={item.id} value={item.id}>{item.code} — {item.name}</option>)}
            </CFormSelect>
          </div>
          <div>
            <CFormLabel htmlFor={`${id}-name`}>Ad</CFormLabel>
            <CFormInput id={`${id}-name`} size="sm" value={name} maxLength={200} onChange={event => setName(event.target.value)} required />
          </div>
          <div>
            <CFormLabel htmlFor={`${id}-barcode`}>Barkod</CFormLabel>
            <CFormInput id={`${id}-barcode`} size="sm" value={barcode} maxLength={32} onChange={event => setBarcode(event.target.value)} />
          </div>
        </form>
      </ErpQuickModal>
    </>
  );
}
