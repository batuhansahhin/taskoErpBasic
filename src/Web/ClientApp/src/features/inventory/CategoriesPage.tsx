import { type FormEvent, useEffect, useState } from 'react';
import {
  CButton,
  CCol,
  CFormCheck,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CRow,
} from '@coreui/react';
import { Download, Pencil, Plus, Tags, Trash2 } from 'lucide-react';
import {
  type ErpActiveFilterChip,
  type ErpListColumn,
  ErpListView,
  ErpQuickModal,
  ErpStatusBadge,
} from '../../shared/components/coreui';
import { isString, usePreference } from '../../shared/storage/preferences';
import { errorText } from '../../shared/api/httpClient';
import {
  type StockCardType,
  type StockCategoryItem,
  createStockCategory,
  deleteStockCategory,
  listStockCategories,
  updateStockCategory,
} from './api/inventoryApi';

const vatRates = ['1', '10', '20'];

const cardTypeLabels: Record<StockCardType, string> = {
  Commercial: 'Ticari mal',
  RawMaterial: 'Hammadde',
  SemiFinished: 'Yarı mamul',
  Finished: 'Mamul',
};

const commonUnits = ['AD', 'KG', 'GR', 'LT', 'MT', 'PK', 'KT', 'KL'];

type CategoryDraft = {
  code: string;
  name: string;
  parentCategoryId: string;
  cardType: StockCardType;
  unitCode: string;
  canPurchase: boolean;
  canSell: boolean;
  purchaseVatRate: string;
  salesVatRate: string;
  defaultPackagingCost: string;
  defaultCommissionRate: string;
};

function money(value: number | string | null | undefined) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function blank(parent?: StockCategoryItem): CategoryDraft {
  return {
    code: '',
    name: '',
    parentCategoryId: parent ? String(parent.id) : '',
    cardType: parent?.cardType ?? 'Commercial',
    unitCode: parent?.unitCode ?? 'AD',
    canPurchase: parent?.canPurchase ?? true,
    canSell: parent?.canSell ?? true,
    purchaseVatRate: String(parent?.purchaseVatRate ?? 20),
    salesVatRate: String(parent?.salesVatRate ?? 20),
    defaultPackagingCost: String(parent?.defaultPackagingCost ?? 0),
    defaultCommissionRate: String(parent?.defaultCommissionRate ?? 0),
  };
}

function suggestChildCode(parent: StockCategoryItem, allRows: StockCategoryItem[]): string {
  const prefix = `${parent.code}.`;
  let maxSeq = 0;
  for (const item of allRows) {
    if (!item.code.startsWith(prefix)) continue;
    const rest = item.code.slice(prefix.length);
    if (/^\d+$/.test(rest)) {
      const seq = Number(rest);
      if (seq > maxSeq) maxSeq = seq;
    }
  }
  return `${parent.code}.${String(maxSeq + 1).padStart(2, '0')}`;
}

export function CategoriesPage() {
  const [rows, setRows] = useState<StockCategoryItem[]>([]);
  const [filter, setFilter] = useState('');
  const [cardTypeFilter, setCardTypeFilter] = usePreference('filters.stockCategories.cardType', '', isString);
  const [editing, setEditing] = useState<'new' | number | null>(null);
  const [draft, setDraft] = useState<CategoryDraft>(blank());
  const [codeTouched, setCodeTouched] = useState(false);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const list = await listStockCategories();
    setRows(list ?? []);
    return list ?? [];
  };

  useEffect(() => {
    load().catch(reason => setError(errorText(reason)));
  }, []);

  const visible = rows.filter(row => {
    if (cardTypeFilter && row.cardType !== cardTypeFilter) return false;
    const q = filter.trim().toLocaleLowerCase('tr-TR');
    if (!q) return true;
    return `${row.code} ${row.name} ${row.parentName}`.toLocaleLowerCase('tr-TR').includes(q);
  });

  const exportCsv = () => {
    const headers = ['Kod', 'Ad', 'Üst Kategori', 'Kart Tipi', 'Birim', 'Alış KDV', 'Satış KDV', 'Paketleme', 'Komisyon %'];
    const lines = [
      headers.join(';'),
      ...visible.map(row => [
        row.code,
        `"${String(row.name || '').replace(/"/g, '""')}"`,
        `"${String(row.parentName || '').replace(/"/g, '""')}"`,
        cardTypeLabels[row.cardType] ?? row.cardType,
        row.unitCode,
        row.purchaseVatRate,
        row.salesVatRate,
        money(row.defaultPackagingCost),
        row.defaultCommissionRate,
      ].join(';')),
    ];
    const blob = new Blob([`\uFEFF${lines.join('\r\n')}`], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = 'urun-gruplari.csv';
    link.click();
    URL.revokeObjectURL(url);
  };

  const openNew = () => {
    setDraft(blank());
    setCodeTouched(false);
    setEditing('new');
    setError('');
    setMessage('');
  };

  const openRow = (row: StockCategoryItem) => {
    setDraft({
      code: row.code,
      name: row.name,
      parentCategoryId: row.parentCategoryId ? String(row.parentCategoryId) : '',
      cardType: row.cardType ?? 'Commercial',
      unitCode: row.unitCode ?? 'AD',
      canPurchase: row.canPurchase ?? true,
      canSell: row.canSell ?? true,
      purchaseVatRate: String(row.purchaseVatRate ?? row.defaultVatRate ?? 20),
      salesVatRate: String(row.salesVatRate ?? row.defaultVatRate ?? 20),
      defaultPackagingCost: String(row.defaultPackagingCost ?? 0),
      defaultCommissionRate: String(row.defaultCommissionRate ?? 0),
    });
    setCodeTouched(true);
    setEditing(row.id);
    setError('');
    setMessage('');
  };

  const handleParentChange = (parentId: string) => {
    const parent = rows.find(item => String(item.id) === parentId);
    setDraft(current => {
      if (editing === 'new' && parent) {
        return {
          ...current,
          parentCategoryId: parentId,
          code: codeTouched && current.code ? current.code : suggestChildCode(parent, rows),
          cardType: parent.cardType,
          unitCode: parent.unitCode,
          canPurchase: parent.canPurchase,
          canSell: parent.canSell,
          purchaseVatRate: String(parent.purchaseVatRate),
          salesVatRate: String(parent.salesVatRate),
          defaultPackagingCost: String(parent.defaultPackagingCost),
          defaultCommissionRate: String(parent.defaultCommissionRate),
        };
      }
      return { ...current, parentCategoryId: parentId };
    });
  };

  const save = async (event?: FormEvent) => {
    event?.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    const salesVat = Number(draft.salesVatRate || 20);
    const body = {
      code: draft.code.trim(),
      name: draft.name.trim(),
      parentCategoryId: draft.parentCategoryId ? Number(draft.parentCategoryId) : null,
      cardType: draft.cardType,
      unitCode: draft.unitCode.trim().toUpperCase() || 'AD',
      canPurchase: draft.canPurchase,
      canSell: draft.canSell,
      purchaseVatRate: Number(draft.purchaseVatRate || salesVat),
      salesVatRate: salesVat,
      defaultVatRate: [1, 10, 20].includes(salesVat) ? salesVat : 20,
      defaultPackagingCost: Number(draft.defaultPackagingCost || 0),
      defaultCommissionRate: Number(draft.defaultCommissionRate || 0),
    };
    try {
      if (editing === 'new') {
        await createStockCategory(body);
        setMessage('Kategori kaydedildi.');
      } else if (typeof editing === 'number') {
        await updateStockCategory(editing, body);
        setMessage('Kategori güncellendi.');
      }
      setEditing(null);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const parents = rows.filter(row => row.id !== editing);

  const removeRow = async (row: StockCategoryItem) => {
    if (!window.confirm(`${row.code} — ${row.name} kategorisini silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteStockCategory(row.id);
      if (editing === row.id) setEditing(null);
      setMessage('Kategori silindi.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const activeFilters: ErpActiveFilterChip[] = cardTypeFilter
    ? [{ key: 'cardType', label: `Kart Tipi: ${cardTypeLabels[cardTypeFilter as StockCardType] ?? cardTypeFilter}`, onRemove: () => setCardTypeFilter('') }]
    : [];

  const columns: ErpListColumn<StockCategoryItem>[] = [
    { key: 'code', label: 'Kod', locked: true, render: row => <span className="tasko-code-link">{row.code}</span> },
    { key: 'name', label: 'Ad', locked: true, render: row => <strong>{row.name}</strong> },
    { key: 'parent', label: 'Üst Kategori', render: row => row.parentName || '—' },
    { key: 'cardType', label: 'Kart Tipi', render: row => <ErpStatusBadge tone="info" label={cardTypeLabels[row.cardType] ?? row.cardType} /> },
    { key: 'unit', label: 'Birim', render: row => row.unitCode },
    { key: 'vat', label: 'Alış / Satış KDV', render: row => `%${row.purchaseVatRate} / %${row.salesVatRate}` },
    { key: 'packaging', label: 'Paketleme', align: 'end', render: row => `${money(row.defaultPackagingCost)} TL` },
    { key: 'commission', label: 'Komisyon %', align: 'end', render: row => `%${row.defaultCommissionRate}` },
  ];

  return (
    <>
      <ErpListView
        storageKey="stockCategories"
        tableId="category-list"
        searchId="category-search"
        icon={<Tags size={20} strokeWidth={2.1} />}
        title="Ürün Grupları"
        subtitle="Hiyerarşik kategori kodları ve yeni stok kartı ön değer mirası"
        error={error}
        message={message}
        searchValue={filter}
        searchPlaceholder="Kod, ad veya üst kategori ara..."
        onSearchChange={setFilter}
        activeFilters={activeFilters}
        onResetFilters={() => setCardTypeFilter('')}
        drawerFilters={(
          <div>
            <CFormLabel htmlFor="filter-category-type">Kart Tipi</CFormLabel>
            <CFormSelect id="filter-category-type" size="sm" value={cardTypeFilter} onChange={event => setCardTypeFilter(event.target.value)}>
              <option value="">Tüm Kart Tipleri</option>
              {Object.entries(cardTypeLabels).map(([value, label]) => (
                <option key={value} value={value}>{label}</option>
              ))}
            </CFormSelect>
          </div>
        )}
        headerActions={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={exportCsv}>
              <Download size={14} aria-hidden="true" />
              <span>Dışa Aktar</span>
            </CButton>
            <CButton id="category-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Kategori</span>
            </CButton>
          </>
        )}
        columns={columns}
        rows={visible}
        rowKey={row => row.id}
        onRowClick={openRow}
        emptyText="Kategori bulunamadı."
        rowActions={row => [
          { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openRow(row) },
          { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => removeRow(row) },
        ]}
      />

      <ErpQuickModal
        visible={editing !== null}
        size="lg"
        title={editing === 'new' ? 'Yeni Kategori' : `${draft.code} — ${draft.name}`}
        onClose={() => setEditing(null)}
        footer={(
          <>
            {editing !== 'new' && (
              <CButton
                type="button"
                color="danger"
                variant="outline"
                className="me-auto"
                onClick={async () => {
                  if (!window.confirm('Kategoriyi silmek istiyor musunuz?')) return;
                  setError('');
                  try {
                    await deleteStockCategory(Number(editing));
                    setEditing(null);
                    setMessage('Kategori silindi.');
                    await load();
                  } catch (reason) {
                    setError(errorText(reason));
                  }
                }}
              >
                Sil
              </CButton>
            )}
            <CButton type="button" color="light" className="tasko-btn-outline" onClick={() => setEditing(null)}>
              Vazgeç
            </CButton>
            <CButton id="category-save" type="submit" form="category-form" color="primary" disabled={saving}>
              Kaydet
            </CButton>
          </>
        )}
      >
        <form id="category-form" onSubmit={save}>
          <CRow className="g-3">
            <CCol xs={12}>
              <CFormLabel htmlFor="category-parent">Üst Kategori</CFormLabel>
              <CFormSelect id="category-parent" value={draft.parentCategoryId} onChange={event => handleParentChange(event.target.value)}>
                <option value="">Yok (Ana kategori)</option>
                {parents.map(row => (
                  <option key={row.id} value={row.id}>{row.code} — {row.name}</option>
                ))}
              </CFormSelect>
            </CCol>
            <CCol md={5}>
              <CFormLabel htmlFor="category-code">Kod (örn. 150 veya 150.01)</CFormLabel>
              <CFormInput
                id="category-code"
                value={draft.code}
                maxLength={16}
                required
                readOnly={editing !== 'new'}
                onChange={event => {
                  setCodeTouched(true);
                  setDraft(current => ({ ...current, code: event.target.value }));
                }}
              />
            </CCol>
            <CCol md={7}>
              <CFormLabel htmlFor="category-name">Ad</CFormLabel>
              <CFormInput id="category-name" value={draft.name} maxLength={200} required onChange={event => setDraft(current => ({ ...current, name: event.target.value }))} />
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="category-card-type">Varsayılan Kart Tipi</CFormLabel>
              <CFormSelect id="category-card-type" value={draft.cardType} onChange={event => setDraft(current => ({ ...current, cardType: event.target.value as StockCardType }))}>
                {Object.entries(cardTypeLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </CFormSelect>
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="category-unit">Temel Birim</CFormLabel>
              <CFormInput
                id="category-unit"
                list="category-unit-options"
                value={draft.unitCode}
                maxLength={8}
                required
                onChange={event => setDraft(current => ({ ...current, unitCode: event.target.value.toUpperCase() }))}
              />
              <datalist id="category-unit-options">
                {commonUnits.map(unit => <option key={unit} value={unit} />)}
              </datalist>
            </CCol>
            <CCol xs={12} className="d-flex gap-4">
              <CFormCheck id="category-can-purchase" label="Satınalınabilir" checked={draft.canPurchase} onChange={event => setDraft(current => ({ ...current, canPurchase: event.target.checked }))} />
              <CFormCheck id="category-can-sell" label="Satılabilir" checked={draft.canSell} onChange={event => setDraft(current => ({ ...current, canSell: event.target.checked }))} />
            </CCol>
            <CCol md={3}>
              <CFormLabel htmlFor="category-purchase-vat">Alış KDV</CFormLabel>
              <CFormSelect id="category-purchase-vat" value={draft.purchaseVatRate} onChange={event => setDraft(current => ({ ...current, purchaseVatRate: event.target.value }))}>
                {vatRates.map(rate => <option key={rate} value={rate}>%{rate}</option>)}
              </CFormSelect>
            </CCol>
            <CCol md={3}>
              <CFormLabel htmlFor="category-sales-vat">Satış KDV</CFormLabel>
              <CFormSelect id="category-sales-vat" value={draft.salesVatRate} onChange={event => setDraft(current => ({ ...current, salesVatRate: event.target.value }))}>
                {vatRates.map(rate => <option key={rate} value={rate}>%{rate}</option>)}
              </CFormSelect>
            </CCol>
            <CCol md={3}>
              <CFormLabel htmlFor="category-packaging">Paketleme (TL)</CFormLabel>
              <CFormInput id="category-packaging" type="number" min="0" step="0.0001" value={draft.defaultPackagingCost} onChange={event => setDraft(current => ({ ...current, defaultPackagingCost: event.target.value }))} />
            </CCol>
            <CCol md={3}>
              <CFormLabel htmlFor="category-commission">Komisyon %</CFormLabel>
              <CFormInput id="category-commission" type="number" min="0" max="100" step="0.0001" value={draft.defaultCommissionRate} onChange={event => setDraft(current => ({ ...current, defaultCommissionRate: event.target.value }))} />
            </CCol>
          </CRow>
        </form>
      </ErpQuickModal>
    </>
  );
}
