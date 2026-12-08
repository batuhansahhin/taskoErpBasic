import { type FormEvent, useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardFooter,
  CCol,
  CFormCheck,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CInputGroup,
  CInputGroupText,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Download, Plus, Search, Tags } from 'lucide-react';
import {
  ErpPageHeader,
  ErpPaginationBar,
  ErpQuickModal,
  ErpStatusBadge,
} from '../../shared/components/coreui';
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
  const [cardTypeFilter, setCardTypeFilter] = useState('');
  const [page, setPage] = useState(1);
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

  const pageSize = 15;
  const visible = rows.filter(row => {
    if (cardTypeFilter && row.cardType !== cardTypeFilter) return false;
    const q = filter.trim().toLocaleLowerCase('tr-TR');
    if (!q) return true;
    return `${row.code} ${row.name} ${row.parentName}`.toLocaleLowerCase('tr-TR').includes(q);
  });
  const totalPages = Math.max(1, Math.ceil(visible.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pagedRows = visible.slice((safePage - 1) * pageSize, safePage * pageSize);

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

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader
        icon={<Tags size={20} strokeWidth={2.1} />}
        title="Ürün Grupları"
        subtitle="Hiyerarşik kategori kodları ve yeni stok kartı ön değer mirası"
        actions={(
          <>
            <CButton type="button" color="light" className="tasko-btn-outline" onClick={exportCsv}>
              <Download size={15} aria-hidden="true" />
              <span>Dışa Aktar</span>
            </CButton>
            <CButton id="category-new" type="button" color="primary" onClick={openNew}>
              <Plus size={15} aria-hidden="true" />
              <span>Yeni Ekle</span>
            </CButton>
          </>
        )}
      />

      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <div className="tasko-toolbar">
          <CInputGroup className="tasko-toolbar-search">
            <CInputGroupText>
              <Search size={15} aria-hidden="true" />
            </CInputGroupText>
            <CFormInput
              id="category-search"
              value={filter}
              onChange={event => { setFilter(event.target.value); setPage(1); }}
              placeholder="Kod, ad veya üst kategori ara..."
              aria-label="Kategori ara"
            />
          </CInputGroup>
          <div className="tasko-toolbar-filters">
            <CFormSelect
              className="tasko-pill-select"
              aria-label="Kart tipi filtresi"
              value={cardTypeFilter}
              onChange={event => { setCardTypeFilter(event.target.value); setPage(1); }}
            >
              <option value="">Tüm Kart Tipleri</option>
              {Object.entries(cardTypeLabels).map(([value, label]) => (
                <option key={value} value={value}>{label}</option>
              ))}
            </CFormSelect>
          </div>
        </div>

        <CTable hover responsive className="tasko-cui-table tasko-clickable-table mb-0" id="category-list">
          <CTableHead>
            <CTableRow>
              <CTableHeaderCell>Kod</CTableHeaderCell>
              <CTableHeaderCell>Ad</CTableHeaderCell>
              <CTableHeaderCell>Üst Kategori</CTableHeaderCell>
              <CTableHeaderCell>Kart Tipi</CTableHeaderCell>
              <CTableHeaderCell>Birim</CTableHeaderCell>
              <CTableHeaderCell>Alış / Satış KDV</CTableHeaderCell>
              <CTableHeaderCell>Paketleme</CTableHeaderCell>
              <CTableHeaderCell>Komisyon %</CTableHeaderCell>
              <CTableHeaderCell className="text-end">İşlem</CTableHeaderCell>
            </CTableRow>
          </CTableHead>
          <CTableBody>
            {pagedRows.length === 0 && (
              <CTableRow>
                <CTableDataCell colSpan={9} className="text-center text-body-secondary py-4">
                  Kayıt yok.
                </CTableDataCell>
              </CTableRow>
            )}
            {pagedRows.map(row => (
              <CTableRow key={row.id} className="tasko-clickable-row" onClick={() => openRow(row)}>
                <CTableDataCell><span className="tasko-code-link">{row.code}</span></CTableDataCell>
                <CTableDataCell><strong>{row.name}</strong></CTableDataCell>
                <CTableDataCell>{row.parentName || '—'}</CTableDataCell>
                <CTableDataCell><ErpStatusBadge tone="info" label={cardTypeLabels[row.cardType] ?? row.cardType} /></CTableDataCell>
                <CTableDataCell>{row.unitCode}</CTableDataCell>
                <CTableDataCell>%{row.purchaseVatRate} / %{row.salesVatRate}</CTableDataCell>
                <CTableDataCell>{money(row.defaultPackagingCost)} TL</CTableDataCell>
                <CTableDataCell>%{row.defaultCommissionRate}</CTableDataCell>
                <CTableDataCell className="text-end" onClick={event => event.stopPropagation()}>
                  <CButton type="button" size="sm" color="primary" variant="ghost" className="tasko-row-btn-primary" onClick={() => openRow(row)}>
                    Düzenle
                  </CButton>
                </CTableDataCell>
              </CTableRow>
            ))}
          </CTableBody>
        </CTable>

        <CCardFooter className="bg-transparent border-top px-3 py-2">
          <ErpPaginationBar
            totalItems={visible.length}
            page={safePage}
            pageSize={pageSize}
            onPageChange={setPage}
          />
        </CCardFooter>
      </CCard>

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
    </div>
  );
}
