import { type FormEvent, useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CFormSwitch,
  CFormTextarea,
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
import { ArrowLeft, BadgePercent, Copy, Package, Pencil, Plus, Search, Trash2 } from 'lucide-react';
import {
  ErpPageHeader,
  ErpPaginationBar,
  ErpQuickModal,
  ErpRowActions,
  ErpStatusBadge,
} from '../../shared/components/coreui';
import { EntityLookupModal, productLookupColumns } from '../../shared/components/EntityLookupModal';
import { errorText } from '../../shared/api/httpClient';
import {
  type PriceKind,
  type PriceListSummaryDto,
  type StockCardListItem,
  copyPriceList,
  createPriceList,
  deletePriceList,
  getPriceList,
  listPriceLists,
  listStockCards,
  updatePriceList,
} from './api/inventoryApi';

type DraftLine = {
  stockCardId: number;
  stockCardCode: string;
  stockCardName: string;
  unitCode: string;
  unitPrice: string;
  discountRate: string;
};

type PriceListDraft = {
  code: string;
  name: string;
  validFrom: string;
  validTo: string;
  isActive: boolean;
  description: string;
  items: DraftLine[];
};

function money(value: number | string) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function emptyDraft(): PriceListDraft {
  return {
    code: '',
    name: '',
    validFrom: '',
    validTo: '',
    isActive: true,
    description: '',
    items: [],
  };
}

export function PriceListsPage({ kind }: { kind: PriceKind }) {
  const isPurchase = kind === 'Purchase';
  const pageTitle = isPurchase ? 'Satınalma Fiyat Listeleri' : 'Satış Fiyat Listeleri';
  const pageSubtitle = isPurchase
    ? 'Tedarikçi satınalma birim fiyatları, tarih aralıkları ve liste kopyalama'
    : 'B2B / toptan satış birim fiyatları, tarih aralıkları ve liste kopyalama';

  const [rows, setRows] = useState<PriceListSummaryDto[]>([]);
  const [filter, setFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState<'all' | 'active' | 'passive'>('all');
  const [page, setPage] = useState(1);

  const [editor, setEditor] = useState<'new' | number | null>(null);
  const [draft, setDraft] = useState<PriceListDraft>(emptyDraft);
  const [pickerOpen, setPickerOpen] = useState(false);
  const [pickerRows, setPickerRows] = useState<StockCardListItem[]>([]);

  const [copySource, setCopySource] = useState<PriceListSummaryDto | null>(null);
  const [copyDraft, setCopyDraft] = useState({ newCode: '', newName: '', adjustmentPercent: '0', validFrom: '', validTo: '' });

  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const list = await listPriceLists(kind);
    setRows(list ?? []);
  };

  useEffect(() => {
    setEditor(null);
    setError('');
    setMessage('');
    load().catch(reason => setError(errorText(reason)));
  }, [kind]);

  useEffect(() => {
    if (!pickerOpen) return undefined;
    listStockCards()
      .then(list => setPickerRows(list ?? []))
      .catch(reason => setError(errorText(reason)));
    return undefined;
  }, [pickerOpen]);

  const pageSize = 15;
  const visibleRows = rows.filter(row => {
    if (statusFilter === 'active' && !row.isActive) return false;
    if (statusFilter === 'passive' && row.isActive) return false;
    const q = filter.trim().toLocaleLowerCase('tr-TR');
    if (!q) return true;
    return `${row.code} ${row.name} ${row.description ?? ''}`.toLocaleLowerCase('tr-TR').includes(q);
  });
  const totalPages = Math.max(1, Math.ceil(visibleRows.length / pageSize));
  const safePage = Math.min(page, totalPages);
  const pagedRows = visibleRows.slice((safePage - 1) * pageSize, safePage * pageSize);

  const openNew = () => {
    setDraft(emptyDraft());
    setEditor('new');
    setError('');
    setMessage('');
  };

  const openEdit = async (row: PriceListSummaryDto) => {
    setError('');
    setMessage('');
    try {
      const detail = await getPriceList(row.id);
      setDraft({
        code: detail.code,
        name: detail.name,
        validFrom: detail.validFrom ?? '',
        validTo: detail.validTo ?? '',
        isActive: detail.isActive,
        description: detail.description ?? '',
        items: detail.items.map(item => ({
          stockCardId: item.stockCardId,
          stockCardCode: item.stockCardCode,
          stockCardName: item.stockCardName,
          unitCode: item.unitCode,
          unitPrice: String(item.unitPrice),
          discountRate: String(item.discountRate),
        })),
      });
      setEditor(row.id);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const openCopy = (row: PriceListSummaryDto) => {
    setCopySource(row);
    setCopyDraft({
      newCode: `${row.code}-KOPYA`,
      newName: `${row.name} (Kopya)`,
      adjustmentPercent: '0',
      validFrom: row.validFrom ?? '',
      validTo: row.validTo ?? '',
    });
    setError('');
    setMessage('');
  };

  const addProductLine = (card: StockCardListItem) => {
    setDraft(current => {
      if (current.items.some(item => item.stockCardId === card.id)) {
        return current;
      }
      return {
        ...current,
        items: [
          ...current.items,
          {
            stockCardId: card.id,
            stockCardCode: card.code,
            stockCardName: card.name,
            unitCode: 'AD',
            unitPrice: String(card.storePrice || 0),
            discountRate: '0',
          },
        ],
      };
    });
    setPickerOpen(false);
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    const items = draft.items.map(item => ({
      stockCardId: item.stockCardId,
      unitPrice: Number(item.unitPrice || 0),
      discountRate: Number(item.discountRate || 0),
    }));
    try {
      if (editor === 'new') {
        await createPriceList({
          code: draft.code.trim(),
          name: draft.name.trim(),
          kind,
          validFrom: draft.validFrom || null,
          validTo: draft.validTo || null,
          isActive: draft.isActive,
          description: draft.description.trim() || null,
          items,
        });
        setMessage('Fiyat listesi oluşturuldu.');
      } else if (typeof editor === 'number') {
        await updatePriceList(editor, {
          name: draft.name.trim(),
          validFrom: draft.validFrom || null,
          validTo: draft.validTo || null,
          isActive: draft.isActive,
          description: draft.description.trim() || null,
          items,
        });
        setMessage('Fiyat listesi güncellendi.');
      }
      setEditor(null);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const confirmCopy = async (event: FormEvent) => {
    event.preventDefault();
    if (!copySource) return;
    setSaving(true);
    setError('');
    setMessage('');
    try {
      await copyPriceList(copySource.id, {
        newCode: copyDraft.newCode.trim(),
        newName: copyDraft.newName.trim(),
        adjustmentPercent: Number(copyDraft.adjustmentPercent || 0),
        validFrom: copyDraft.validFrom || null,
        validTo: copyDraft.validTo || null,
      });
      setCopySource(null);
      setMessage('Fiyat listesi kopyalandı.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const remove = async (row: PriceListSummaryDto) => {
    if (!window.confirm(`${row.code} — ${row.name} fiyat listesini silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deletePriceList(row.id);
      setMessage('Fiyat listesi silindi.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  if (editor !== null) {
    return (
      <div className="d-flex flex-column gap-3" style={{ maxWidth: '1200px' }}>
        <ErpPageHeader
          icon={<BadgePercent size={20} strokeWidth={2.1} />}
          title={editor === 'new' ? `Yeni ${isPurchase ? 'Satınalma' : 'Satış'} Fiyat Listesi` : `${draft.code} — ${draft.name}`}
          subtitle={pageSubtitle}
          actions={(
            <CButton type="button" size="sm" color="light" className="tasko-btn-ghost" onClick={() => setEditor(null)}>
              <ArrowLeft size={14} aria-hidden="true" />
              <span>Listeye Dön</span>
            </CButton>
          )}
        />

        {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}

        <CCard className="tasko-cui-card">
          <form onSubmit={save}>
            <CCardBody className="tasko-calm-form">
              <div className="tasko-form-section">
                <div className="tasko-form-section-title">Liste Bilgileri</div>
                <CRow className="g-3">
                  <CCol md={3}>
                    <CFormLabel htmlFor="pl-code">Liste Kodu</CFormLabel>
                    <CFormInput
                      id="pl-code"
                      value={draft.code}
                      maxLength={32}
                      required
                      readOnly={editor !== 'new'}
                      placeholder={isPurchase ? 'ALIS-2026' : 'SATIS-2026'}
                      onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
                    />
                  </CCol>
                  <CCol md={5}>
                    <CFormLabel htmlFor="pl-name">Liste Adı</CFormLabel>
                    <CFormInput
                      id="pl-name"
                      value={draft.name}
                      maxLength={200}
                      required
                      onChange={event => setDraft(current => ({ ...current, name: event.target.value }))}
                    />
                  </CCol>
                  <CCol md={2}>
                    <CFormLabel htmlFor="pl-from">Geçerlilik Başlangıç</CFormLabel>
                    <CFormInput
                      id="pl-from"
                      type="date"
                      value={draft.validFrom}
                      onChange={event => setDraft(current => ({ ...current, validFrom: event.target.value }))}
                    />
                  </CCol>
                  <CCol md={2}>
                    <CFormLabel htmlFor="pl-to">Geçerlilik Bitiş</CFormLabel>
                    <CFormInput
                      id="pl-to"
                      type="date"
                      value={draft.validTo}
                      onChange={event => setDraft(current => ({ ...current, validTo: event.target.value }))}
                    />
                  </CCol>
                  <CCol md={9}>
                    <CFormLabel htmlFor="pl-desc">Açıklama</CFormLabel>
                    <CFormTextarea
                      id="pl-desc"
                      rows={2}
                      maxLength={500}
                      value={draft.description}
                      onChange={event => setDraft(current => ({ ...current, description: event.target.value }))}
                    />
                  </CCol>
                  <CCol md={3} className="d-flex align-items-end pb-2">
                    <CFormSwitch
                      id="pl-active"
                      label="Aktif Liste"
                      checked={draft.isActive}
                      onChange={event => setDraft(current => ({ ...current, isActive: event.target.checked }))}
                    />
                  </CCol>
                </CRow>
              </div>

              <div className="tasko-form-section">
                <div className="d-flex align-items-center justify-content-between mb-3">
                  <div className="tasko-form-section-title mb-0">Ürün Fiyat Satırları ({draft.items.length})</div>
                  <CButton type="button" size="sm" color="primary" onClick={() => setPickerOpen(true)}>
                    <Package size={14} style={{ color: 'var(--tasko-gold)' }} aria-hidden="true" />
                    <span>Stoktan Ürün Ekle</span>
                  </CButton>
                </div>

                <div className="border rounded overflow-hidden">
                  <CTable hover responsive className="tasko-cui-table mb-0" id="price-list-items">
                    <CTableHead>
                      <CTableRow>
                        <CTableHeaderCell>Stok Kodu</CTableHeaderCell>
                        <CTableHeaderCell>Ürün Adı</CTableHeaderCell>
                        <CTableHeaderCell style={{ width: '11rem' }}>Birim Fiyat (TL)</CTableHeaderCell>
                        <CTableHeaderCell style={{ width: '9rem' }}>İskonto (%)</CTableHeaderCell>
                        <CTableHeaderCell className="text-end">Net Fiyat</CTableHeaderCell>
                        <CTableHeaderCell className="text-end" style={{ width: '3.5rem' }}></CTableHeaderCell>
                      </CTableRow>
                    </CTableHead>
                    <CTableBody>
                      {draft.items.length === 0 && (
                        <CTableRow>
                          <CTableDataCell colSpan={6} className="text-center text-body-secondary py-4">
                            Henüz ürün eklenmedi. &ldquo;Stoktan Ürün Ekle&rdquo; ile satır ekleyin.
                          </CTableDataCell>
                        </CTableRow>
                      )}
                      {draft.items.map(item => {
                        const unit = Number(item.unitPrice || 0);
                        const disc = Number(item.discountRate || 0);
                        const net = unit * (1 - disc / 100);
                        return (
                          <CTableRow key={item.stockCardId}>
                            <CTableDataCell><span className="tasko-code-link">{item.stockCardCode}</span></CTableDataCell>
                            <CTableDataCell><strong>{item.stockCardName}</strong></CTableDataCell>
                            <CTableDataCell>
                              <CFormInput
                                size="sm"
                                type="number"
                                min="0"
                                step="0.01"
                                value={item.unitPrice}
                                onChange={event => setDraft(current => ({
                                  ...current,
                                  items: current.items.map(line =>
                                    line.stockCardId === item.stockCardId ? { ...line, unitPrice: event.target.value } : line),
                                }))}
                              />
                            </CTableDataCell>
                            <CTableDataCell>
                              <CFormInput
                                size="sm"
                                type="number"
                                min="0"
                                max="100"
                                step="0.01"
                                value={item.discountRate}
                                onChange={event => setDraft(current => ({
                                  ...current,
                                  items: current.items.map(line =>
                                    line.stockCardId === item.stockCardId ? { ...line, discountRate: event.target.value } : line),
                                }))}
                              />
                            </CTableDataCell>
                            <CTableDataCell className="text-end font-monospace"><strong>{money(net)} TL</strong></CTableDataCell>
                            <CTableDataCell className="text-end">
                              <CButton
                                type="button"
                                size="sm"
                                color="danger"
                                variant="ghost"
                                aria-label="Satırı sil"
                                onClick={() => setDraft(current => ({
                                  ...current,
                                  items: current.items.filter(line => line.stockCardId !== item.stockCardId),
                                }))}
                              >
                                <Trash2 size={14} aria-hidden="true" />
                              </CButton>
                            </CTableDataCell>
                          </CTableRow>
                        );
                      })}
                    </CTableBody>
                  </CTable>
                </div>
              </div>
            </CCardBody>

            <CCardFooter className="tasko-card-action-bar">
              <CButton type="button" color="light" className="tasko-btn-ghost" onClick={() => setEditor(null)}>
                Vazgeç
              </CButton>
              <CButton id="pl-save" type="submit" color="primary" disabled={saving}>
                Kaydet
              </CButton>
            </CCardFooter>
          </form>
        </CCard>

        {pickerOpen && (
          <EntityLookupModal
            title="Stok Kartı Seçiniz"
            dialogId="pl-product-picker"
            rows={pickerRows}
            columns={productLookupColumns}
            rowKey={row => row.id}
            searchText={row => [row.code, row.name, row.barcode].filter(Boolean).join(' ')}
            onClose={() => setPickerOpen(false)}
            onConfirm={addProductLine}
          />
        )}
      </div>
    );
  }

  return (
    <div className="d-flex flex-column gap-3" style={{ maxWidth: '1200px' }}>
      <ErpPageHeader
        icon={<BadgePercent size={20} strokeWidth={2.1} />}
        title={pageTitle}
        subtitle={pageSubtitle}
        actions={(
          <CButton id="price-list-new" type="button" size="sm" color="primary" onClick={openNew}>
            <Plus size={15} aria-hidden="true" />
            <span>Yeni Liste</span>
          </CButton>
        )}
      />

      {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0 py-2 small">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <div className="tasko-toolbar">
          <CInputGroup size="sm" className="tasko-toolbar-search">
            <CInputGroupText>
              <Search size={14} aria-hidden="true" />
            </CInputGroupText>
            <CFormInput
              id="price-list-search"
              value={filter}
              onChange={event => { setFilter(event.target.value); setPage(1); }}
              placeholder="Liste kodu veya adı ara..."
              aria-label="Fiyat listesi ara"
            />
          </CInputGroup>

          <div className="tasko-toolbar-filters">
            <CFormSelect
              size="sm"
              className="tasko-pill-select"
              aria-label="Durum filtresi"
              value={statusFilter}
              onChange={event => { setStatusFilter(event.target.value as 'all' | 'active' | 'passive'); setPage(1); }}
            >
              <option value="all">Tüm Durumlar</option>
              <option value="active">Aktif</option>
              <option value="passive">Pasif</option>
            </CFormSelect>
          </div>
        </div>

        <CTable hover responsive className="tasko-cui-table tasko-clickable-table mb-0" id="price-list-table">
          <CTableHead>
            <CTableRow>
              <CTableHeaderCell>Kod</CTableHeaderCell>
              <CTableHeaderCell>Liste Adı</CTableHeaderCell>
              <CTableHeaderCell>Geçerlilik</CTableHeaderCell>
              <CTableHeaderCell>Ürün Sayısı</CTableHeaderCell>
              <CTableHeaderCell>Durum</CTableHeaderCell>
              <CTableHeaderCell className="text-end" style={{ width: '3.5rem' }}></CTableHeaderCell>
            </CTableRow>
          </CTableHead>
          <CTableBody>
            {pagedRows.length === 0 && (
              <CTableRow>
                <CTableDataCell colSpan={6} className="text-center text-body-secondary py-4">
                  Henüz fiyat listesi tanımlanmadı.
                </CTableDataCell>
              </CTableRow>
            )}
            {pagedRows.map(row => (
              <CTableRow key={row.id} className="tasko-clickable-row" onClick={() => openEdit(row)}>
                <CTableDataCell><span className="tasko-code-link">{row.code}</span></CTableDataCell>
                <CTableDataCell><strong>{row.name}</strong></CTableDataCell>
                <CTableDataCell className="small text-body-secondary">
                  {row.validFrom || row.validTo ? `${row.validFrom || '—'} → ${row.validTo || '—'}` : 'Süresiz'}
                </CTableDataCell>
                <CTableDataCell><ErpStatusBadge tone="info" label={`${row.itemCount} ürün`} /></CTableDataCell>
                <CTableDataCell>
                  <ErpStatusBadge tone={row.isActive ? 'success' : 'secondary'} label={row.isActive ? 'Aktif' : 'Pasif'} />
                </CTableDataCell>
                <CTableDataCell className="text-end">
                  <ErpRowActions
                    ariaLabel={`${row.code} işlemleri`}
                    items={[
                      {
                        key: 'edit',
                        label: 'Düzenle',
                        icon: <Pencil size={14} aria-hidden="true" />,
                        onClick: () => openEdit(row),
                      },
                      {
                        key: 'copy',
                        label: 'Listeyi Kopyala',
                        icon: <Copy size={14} aria-hidden="true" />,
                        onClick: () => openCopy(row),
                      },
                      { type: 'divider', key: 'div-1' },
                      {
                        key: 'delete',
                        label: 'Sil',
                        icon: <Trash2 size={14} aria-hidden="true" />,
                        danger: true,
                        onClick: () => remove(row),
                      },
                    ]}
                  />
                </CTableDataCell>
              </CTableRow>
            ))}
          </CTableBody>
        </CTable>

        <CCardFooter className="bg-transparent border-top px-3 py-2">
          <ErpPaginationBar
            totalItems={visibleRows.length}
            page={safePage}
            pageSize={pageSize}
            onPageChange={setPage}
          />
        </CCardFooter>
      </CCard>

      <ErpQuickModal
        visible={copySource !== null}
        title="Fiyat Listesini Kopyala"
        subtitle={copySource ? `Kaynak: ${copySource.code} — ${copySource.name}` : undefined}
        onClose={() => setCopySource(null)}
        footer={(
          <>
            <CButton type="button" color="light" className="tasko-btn-ghost" onClick={() => setCopySource(null)}>
              Vazgeç
            </CButton>
            <CButton type="submit" form="pl-copy-form" color="primary" disabled={saving}>
              Kopyala
            </CButton>
          </>
        )}
      >
        <form id="pl-copy-form" onSubmit={confirmCopy} className="tasko-calm-form p-0">
          <CRow className="g-3">
            <CCol md={5}>
              <CFormLabel htmlFor="pl-copy-code">Yeni Liste Kodu</CFormLabel>
              <CFormInput
                id="pl-copy-code"
                required
                maxLength={32}
                value={copyDraft.newCode}
                onChange={event => setCopyDraft(current => ({ ...current, newCode: event.target.value }))}
              />
            </CCol>
            <CCol md={7}>
              <CFormLabel htmlFor="pl-copy-name">Yeni Liste Adı</CFormLabel>
              <CFormInput
                id="pl-copy-name"
                required
                maxLength={200}
                value={copyDraft.newName}
                onChange={event => setCopyDraft(current => ({ ...current, newName: event.target.value }))}
              />
            </CCol>
            <CCol md={4}>
              <CFormLabel htmlFor="pl-copy-pct">Fiyat Değişimi (%)</CFormLabel>
              <CFormInput
                id="pl-copy-pct"
                type="number"
                min="-99"
                max="500"
                step="0.5"
                value={copyDraft.adjustmentPercent}
                onChange={event => setCopyDraft(current => ({ ...current, adjustmentPercent: event.target.value }))}
              />
            </CCol>
            <CCol md={4}>
              <CFormLabel htmlFor="pl-copy-from">Başlangıç</CFormLabel>
              <CFormInput
                id="pl-copy-from"
                type="date"
                value={copyDraft.validFrom}
                onChange={event => setCopyDraft(current => ({ ...current, validFrom: event.target.value }))}
              />
            </CCol>
            <CCol md={4}>
              <CFormLabel htmlFor="pl-copy-to">Bitiş</CFormLabel>
              <CFormInput
                id="pl-copy-to"
                type="date"
                value={copyDraft.validTo}
                onChange={event => setCopyDraft(current => ({ ...current, validTo: event.target.value }))}
              />
            </CCol>
          </CRow>
        </form>
      </ErpQuickModal>
    </div>
  );
}
