import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import {
  CAlert,
  CBadge,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCol,
  CFormCheck,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { ArrowLeft, CheckCircle2, Eye, Plus, RotateCcw, Trash2 } from 'lucide-react';
import { AdornedSelect } from '../../shared/components/AdornedSelect';
import { BarcodeScannerInput } from '../../shared/components/BarcodeScannerInput';
import { EntityLookupModal, partyLookupColumns } from '../../shared/components/EntityLookupModal';
import {
  type ErpActiveFilterChip,
  type ErpListColumn,
  ErpListView,
  ErpPageHeader,
  ErpQuickModal,
  type ErpRowActionItem,
  ErpStatusBadge,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import { money, todayInput } from '../../shared/utils/formatters';
import { listCustomers } from '../finance/api/financeApi';
import {
  createStockEntry,
  getStockEntry,
  type LookupItem,
  type StockEntryCardLookup,
  type StockEntryDetail,
  type StockEntryLine,
  getStockEntryLookups,
  listStockEntries,
  postStockEntry,
} from './api/inventoryApi';

type Line = { key: string; stockCardId: number; code: string; name: string; quantity: string };

type ReturnDocRow = {
  id: number;
  documentNo: string;
  documentDate: string;
  warehouseName: string;
  status: string;
  totalQuantity: number;
  postedStockQuantity: number;
  description?: string | null;
  returnKind: 'ReturnIn' | 'WasteOut';
};

type CustomerModalRow = {
  id: number;
  code: string;
  name: string;
  phone: string | null;
  balance: number | null;
};

export function ReturnProcessingPage() {
  const barcodeRef = useRef<HTMLInputElement>(null);
  const [viewMode, setViewMode] = useState<'list' | 'form'>('list');

  const [warehouses, setWarehouses] = useState<LookupItem[]>([]);
  const [cards, setCards] = useState<StockEntryCardLookup[]>([]);
  const [customers, setCustomers] = useState<CustomerModalRow[]>([]);
  const [rows, setRows] = useState<ReturnDocRow[]>([]);
  const [detail, setDetail] = useState<StockEntryDetail | null>(null);

  // List filters
  const [search, setSearch] = useState('');
  const [kindFilter, setKindFilter] = useState('all');
  const [warehouseFilter, setWarehouseFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('all');
  const [dateFrom, setDateFrom] = useState('');
  const [dateTo, setDateTo] = useState('');

  // Form state
  const [warehouseId, setWarehouseId] = useState('');
  const [date, setDate] = useState(todayInput);
  const [barcode, setBarcode] = useState('');
  const [selectedCardId, setSelectedCardId] = useState<number | null>(null);
  const [lines, setLines] = useState<Line[]>([]);
  const [damaged, setDamaged] = useState(false);
  const [customerId, setCustomerId] = useState('');
  const [customerLookup, setCustomerLookup] = useState(false);

  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const [lookups, customerRows, returnInDocs, wasteDocs] = await Promise.all([
      getStockEntryLookups(),
      listCustomers(),
      listStockEntries('ReturnIn'),
      listStockEntries('WasteOut'),
    ]);
    setWarehouses(lookups.warehouses ?? []);
    setCards(lookups.stockCards ?? []);
    setWarehouseId(current => current || String(lookups.warehouses?.[0]?.id ?? ''));
    setCustomers((customerRows ?? []).map(row => ({
      id: row.id,
      code: row.code,
      name: row.name,
      phone: row.phone ?? null,
      balance: row.balance ?? null,
    })));
    const combined: ReturnDocRow[] = [
      ...(returnInDocs ?? []).map(doc => ({ ...doc, returnKind: 'ReturnIn' as const })),
      ...(wasteDocs ?? []).map(doc => ({ ...doc, returnKind: 'WasteOut' as const })),
    ].sort((a, b) => b.id - a.id);
    setRows(combined);
  };

  useEffect(() => {
    load().catch(reason => setError(errorText(reason)));
  }, []);

  const openNewForm = () => {
    setError('');
    setMessage('');
    setDate(todayInput());
    setDamaged(false);
    setCustomerId('');
    setLines([]);
    setBarcode('');
    setSelectedCardId(null);
    setViewMode('form');
    requestAnimationFrame(() => barcodeRef.current?.focus());
  };

  const resolveCard = () => {
    if (selectedCardId) return cards.find(card => card.id === selectedCardId);
    const needle = barcode.trim().toLocaleLowerCase('tr-TR');
    return cards.find(card =>
      String(card.barcode || '').toLocaleLowerCase('tr-TR') === needle
      || String(card.code || '').toLocaleLowerCase('tr-TR') === needle
      || (card.barcodes || []).some((item: string) => item.toLocaleLowerCase('tr-TR') === needle));
  };

  const addLine = () => {
    const card = resolveCard();
    if (!card) {
      setError('Ürün bulunamadı.');
      return;
    }
    setError('');
    setLines(current => {
      const existing = current.find(line => line.stockCardId === card.id);
      if (existing) {
        return current.map(line => (line.key === existing.key
          ? { ...line, quantity: String(Number(line.quantity || 0) + 1) }
          : line));
      }
      return [...current, { key: `${card.id}-${Date.now()}`, stockCardId: card.id, code: card.code, name: card.name, quantity: '1' }];
    });
    setBarcode('');
    setSelectedCardId(null);
    barcodeRef.current?.focus();
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (!lines.length) {
      setError('En az bir satır girin.');
      return;
    }
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const id = await createStockEntry({
        documentType: damaged ? 'WasteOut' : 'ReturnIn',
        documentDate: date,
        warehouseId: Number(warehouseId),
        customerId: customerId ? Number(customerId) : null,
        movementSign: damaged ? 0 : undefined,
        description: damaged ? 'Hasarlı iade' : 'İade',
        lines: lines.map(line => ({ stockCardId: line.stockCardId, quantity: Number(line.quantity), unitCost: 0 })),
      });
      setMessage(`Taslak #${id} kaydedildi. Stok henüz değişmedi.`);
      setLines([]);
      await load();
      setViewMode('list');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const openDetail = async (id: number) => {
    setError('');
    try {
      setDetail(await getStockEntry(id));
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const post = async (row: { id: number; documentNo: string; returnKind?: 'ReturnIn' | 'WasteOut' }) => {
    setError('');
    setMessage('');
    try {
      await postStockEntry(row.id);
      setMessage(row.returnKind === 'ReturnIn'
        ? `${row.documentNo} işlendi. Stok güncellendi.`
        : `${row.documentNo} işlendi.`);
      setDetail(null);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const warehouseNames = useMemo(() => {
    const set = new Set<string>();
    rows.forEach(row => { if (row.warehouseName) set.add(row.warehouseName); });
    return Array.from(set).sort((a, b) => a.localeCompare(b, 'tr-TR'));
  }, [rows]);

  const filteredRows = useMemo(() => {
    const needle = search.trim().toLocaleLowerCase('tr-TR');
    return rows.filter(row => {
      if (kindFilter !== 'all' && row.returnKind !== kindFilter) return false;
      if (warehouseFilter && row.warehouseName !== warehouseFilter) return false;
      if (statusFilter !== 'all' && row.status !== statusFilter) return false;
      if (dateFrom && String(row.documentDate).slice(0, 10) < dateFrom) return false;
      if (dateTo && String(row.documentDate).slice(0, 10) > dateTo) return false;
      if (!needle) return true;
      return [row.documentNo, row.warehouseName, row.description]
        .filter(Boolean)
        .some(value => String(value).toLocaleLowerCase('tr-TR').includes(needle));
    });
  }, [rows, search, kindFilter, warehouseFilter, statusFilter, dateFrom, dateTo]);

  const activeFilters = useMemo<ErpActiveFilterChip[]>(() => {
    const chips: ErpActiveFilterChip[] = [];
    if (kindFilter !== 'all') {
      chips.push({
        key: 'kind',
        label: `Tür: ${kindFilter === 'ReturnIn' ? 'Sağlam İade' : 'Hasarlı / Fire'}`,
        onRemove: () => setKindFilter('all'),
      });
    }
    if (warehouseFilter) chips.push({ key: 'warehouse', label: `Depo: ${warehouseFilter}`, onRemove: () => setWarehouseFilter('') });
    if (statusFilter !== 'all') {
      chips.push({
        key: 'status',
        label: `Durum: ${statusFilter === 'Posted' ? 'İşlendi' : 'Taslak'}`,
        onRemove: () => setStatusFilter('all'),
      });
    }
    if (dateFrom) chips.push({ key: 'dateFrom', label: `Başlangıç: ${dateFrom}`, onRemove: () => setDateFrom('') });
    if (dateTo) chips.push({ key: 'dateTo', label: `Bitiş: ${dateTo}`, onRemove: () => setDateTo('') });
    return chips;
  }, [kindFilter, warehouseFilter, statusFilter, dateFrom, dateTo]);

  const resetFilters = () => {
    setKindFilter('all');
    setWarehouseFilter('');
    setStatusFilter('all');
    setDateFrom('');
    setDateTo('');
  };

  const columns = useMemo<ErpListColumn<ReturnDocRow>[]>(() => [
    {
      key: 'documentNo',
      label: 'Belge No',
      locked: true,
      render: row => <span className="font-monospace fw-semibold">{row.documentNo}</span>,
    },
    {
      key: 'returnKind',
      label: 'İade Türü',
      render: row => (
        <CBadge color={row.returnKind === 'ReturnIn' ? 'info' : 'secondary'}>
          {row.returnKind === 'ReturnIn' ? 'Sağlam İade' : 'Hasarlı / Fire'}
        </CBadge>
      ),
    },
    {
      key: 'documentDate',
      label: 'Tarih',
      render: row => <span className="font-monospace">{String(row.documentDate).slice(0, 10)}</span>,
    },
    {
      key: 'warehouseName',
      label: 'Depo',
      render: row => row.warehouseName,
    },
    {
      key: 'status',
      label: 'Durum',
      render: row => (
        <ErpStatusBadge
          tone={row.status === 'Posted' ? 'success' : 'warning'}
          label={row.status === 'Posted' ? 'İşlendi' : 'Taslak'}
        />
      ),
    },
    {
      key: 'totalQuantity',
      label: 'Miktar',
      align: 'end',
      render: row => <span className="font-monospace">{row.totalQuantity}</span>,
    },
    {
      key: 'postedStockQuantity',
      label: 'İşlenen Stok',
      align: 'end',
      render: row => <span className="font-monospace">{row.postedStockQuantity}</span>,
    },
  ], []);

  const rowActions = (row: ReturnDocRow): ErpRowActionItem[] => {
    const items: ErpRowActionItem[] = [
      { key: 'inspect', label: 'İncele', icon: <Eye size={14} />, onClick: () => openDetail(row.id) },
    ];
    if (row.status === 'Draft') {
      items.push(
        { type: 'divider', key: 'div-post' },
        { key: 'post', label: 'Onayla / İşle', icon: <CheckCircle2 size={14} />, onClick: () => post(row) },
      );
    }
    return items;
  };

  const detailModal = (
    <ErpQuickModal
      visible={Boolean(detail)}
      title={detail?.documentNo ?? 'İade Belgesi'}
      subtitle={detail ? `${String(detail.documentDate).slice(0, 10)} · ${detail.warehouseName}` : undefined}
      size="lg"
      onClose={() => setDetail(null)}
      footer={(
        <>
          <CButton size="sm" color="light" className="tasko-btn-outline" onClick={() => setDetail(null)}>Kapat</CButton>
          {detail?.status === 'Draft' && (
            <CButton size="sm" color="primary" onClick={() => post(detail)}>
              <CheckCircle2 size={14} className="me-1" />
              Onayla / İşle
            </CButton>
          )}
        </>
      )}
    >
      {detail && (
        <div className="d-flex flex-column gap-3">
          <div className="d-flex align-items-center justify-content-between">
            <ErpStatusBadge
              tone={detail.status === 'Posted' ? 'success' : 'warning'}
              label={detail.status === 'Posted' ? 'İşlendi' : 'Taslak'}
            />
            <span className="small text-body-secondary">{(detail.lines ?? []).length} satır</span>
          </div>
          <CTable small hover responsive className="tasko-cui-table mb-0">
            <CTableHead>
              <CTableRow>
                <CTableHeaderCell>Ürün</CTableHeaderCell>
                <CTableHeaderCell>Barkod</CTableHeaderCell>
                <CTableHeaderCell className="text-end">Miktar</CTableHeaderCell>
                <CTableHeaderCell className="text-end">Birim Maliyet</CTableHeaderCell>
              </CTableRow>
            </CTableHead>
            <CTableBody>
              {(detail.lines ?? []).map((line: StockEntryLine, idx: number) => (
                <CTableRow key={`${line.code}-${idx}`}>
                  <CTableDataCell>{line.code} — {line.name}</CTableDataCell>
                  <CTableDataCell className="font-monospace">{line.barcode || '—'}</CTableDataCell>
                  <CTableDataCell className="text-end font-monospace">{line.quantity}</CTableDataCell>
                  <CTableDataCell className="text-end font-monospace">{money(line.unitCost)}</CTableDataCell>
                </CTableRow>
              ))}
            </CTableBody>
          </CTable>
        </div>
      )}
    </ErpQuickModal>
  );

  if (viewMode === 'list') {
    return (
      <>
        <ErpListView<ReturnDocRow>
          storageKey="tasko.cols.stockReturn"
          tableId="stock-return-list"
          searchId="stock-return-search"
          icon={<RotateCcw size={18} />}
          title="İade İşlemleri"
          subtitle={`${filteredRows.length} belge · Sağlam ve hasarlı müşteri iade fişleri`}
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Belge no, depo veya açıklama ara..."
          onSearchChange={setSearch}
          activeFilters={activeFilters}
          onResetFilters={resetFilters}
          headerActions={(
            <CButton type="button" size="sm" color="primary" onClick={openNewForm}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni İade</span>
            </CButton>
          )}
          drawerFilters={(
            <>
              <div>
                <CFormLabel htmlFor="return-filter-kind">İade Türü</CFormLabel>
                <CFormSelect id="return-filter-kind" size="sm" value={kindFilter} onChange={event => setKindFilter(event.target.value)}>
                  <option value="all">Tümü</option>
                  <option value="ReturnIn">Sağlam İade (Stok Girer)</option>
                  <option value="WasteOut">Hasarlı / Fire</option>
                </CFormSelect>
              </div>
              <div>
                <CFormLabel htmlFor="return-filter-warehouse">Depo</CFormLabel>
                <CFormSelect id="return-filter-warehouse" size="sm" value={warehouseFilter} onChange={event => setWarehouseFilter(event.target.value)}>
                  <option value="">Tüm Depolar</option>
                  {warehouseNames.map(name => (
                    <option key={name} value={name}>{name}</option>
                  ))}
                </CFormSelect>
              </div>
              <div>
                <CFormLabel htmlFor="return-filter-status">Durum</CFormLabel>
                <CFormSelect id="return-filter-status" size="sm" value={statusFilter} onChange={event => setStatusFilter(event.target.value)}>
                  <option value="all">Tümü</option>
                  <option value="Draft">Taslak</option>
                  <option value="Posted">İşlendi</option>
                </CFormSelect>
              </div>
              <CRow className="g-2">
                <CCol xs={6}>
                  <CFormLabel htmlFor="return-filter-from">Başlangıç</CFormLabel>
                  <CFormInput id="return-filter-from" type="date" size="sm" value={dateFrom} onChange={event => setDateFrom(event.target.value)} />
                </CCol>
                <CCol xs={6}>
                  <CFormLabel htmlFor="return-filter-to">Bitiş</CFormLabel>
                  <CFormInput id="return-filter-to" type="date" size="sm" value={dateTo} onChange={event => setDateTo(event.target.value)} />
                </CCol>
              </CRow>
            </>
          )}
          columns={columns}
          rows={filteredRows}
          rowKey={row => `${row.returnKind}-${row.id}`}
          onRowClick={row => openDetail(row.id)}
          rowActions={rowActions}
          emptyText="Henüz iade fişi yok."
        />
        {detailModal}
      </>
    );
  }

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader
        icon={<RotateCcw size={18} />}
        title="Yeni İade Kaydı"
        subtitle="İade alınan ürünleri okutun; hasarlı ürünler stoğa alınmadan kayıt altına alınır."
        actions={(
          <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setViewMode('list')}>
            <ArrowLeft size={14} aria-hidden="true" />
            <span>Listeye Dön</span>
          </CButton>
        )}
      />

      {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}
      {message && <CAlert color="success" id="return-message" className="mb-0 py-2 small">{message}</CAlert>}

      <CCard className="tasko-cui-card tasko-calm-form">
        <form id="return-form" onSubmit={submit}>
          <CCardBody className="d-flex flex-column gap-3">
            <CRow className="g-3 align-items-end">
              <CCol md={2}>
                <CFormLabel htmlFor="return-date">Tarih</CFormLabel>
                <CFormInput id="return-date" type="date" size="sm" value={date} onChange={event => setDate(event.target.value)} required />
              </CCol>
              <CCol md={3}>
                <CFormLabel htmlFor="return-warehouse">Depo</CFormLabel>
                <CFormSelect id="return-warehouse" size="sm" value={warehouseId} onChange={event => setWarehouseId(event.target.value)}>
                  {warehouses.map(warehouse => <option key={warehouse.id} value={warehouse.id}>{warehouse.title}</option>)}
                </CFormSelect>
              </CCol>
              <CCol md={4}>
                <CFormLabel htmlFor="return-customer">Veresiye Müşterisi</CFormLabel>
                <AdornedSelect
                  id="return-customer"
                  value={customerId}
                  onChange={setCustomerId}
                  onBrowse={() => setCustomerLookup(true)}
                  browseLabel="Cari Kart Seç"
                >
                  <option value="">Yok</option>
                  {customers.map(customer => (
                    <option key={customer.id} value={customer.id}>{customer.name}</option>
                  ))}
                </AdornedSelect>
              </CCol>
              <CCol md={3} className="pb-1">
                <CFormCheck
                  id="return-damaged"
                  label="Hasarlı (stok girmez)"
                  checked={damaged}
                  onChange={event => setDamaged(event.target.checked)}
                />
              </CCol>
            </CRow>

            <div className="d-flex align-items-end gap-2">
              <div className="flex-grow-1">
                <BarcodeScannerInput
                  id="return-barcode"
                  inputRef={barcodeRef}
                  value={barcode}
                  selectedId={selectedCardId}
                  onChange={value => { setBarcode(value); setSelectedCardId(null); }}
                  onCreated={card => { setBarcode(card.barcode || card.code); setSelectedCardId(card.id); }}
                />
              </div>
              <CButton type="button" size="sm" color="primary" className="text-nowrap" onClick={addLine}>
                <Plus size={14} className="me-1" />
                Satıra Ekle
              </CButton>
            </div>

            <CTable hover responsive className="tasko-cui-table mb-0">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell style={{ width: '160px' }}>Kod</CTableHeaderCell>
                  <CTableHeaderCell>Ürün</CTableHeaderCell>
                  <CTableHeaderCell style={{ width: '160px' }}>Miktar</CTableHeaderCell>
                  <CTableHeaderCell className="text-end" style={{ width: '56px' }}></CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {lines.length === 0 && (
                  <CTableRow>
                    <CTableDataCell colSpan={4} className="text-center text-body-secondary py-4">
                      İade satırı eklemek için ürün seçin veya barkod okutun.
                    </CTableDataCell>
                  </CTableRow>
                )}
                {lines.map(line => (
                  <CTableRow key={line.key}>
                    <CTableDataCell className="font-monospace">{line.code}</CTableDataCell>
                    <CTableDataCell className="fw-semibold">{line.name}</CTableDataCell>
                    <CTableDataCell>
                      <CFormInput
                        aria-label="Miktar"
                        type="number"
                        size="sm"
                        min="0.0001"
                        step="any"
                        value={line.quantity}
                        onChange={event => setLines(current => current.map(item => (item.key === line.key ? { ...item, quantity: event.target.value } : item)))}
                      />
                    </CTableDataCell>
                    <CTableDataCell className="text-end">
                      <CButton
                        type="button"
                        size="sm"
                        color="light"
                        className="tasko-btn-ghost text-danger"
                        aria-label="Satırı çıkar"
                        onClick={() => setLines(current => current.filter(item => item.key !== line.key))}
                      >
                        <Trash2 size={14} />
                      </CButton>
                    </CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          </CCardBody>

          <CCardFooter className="bg-transparent border-top d-flex justify-content-end gap-2 px-3 py-2">
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setViewMode('list')}>
              Vazgeç
            </CButton>
            <CButton id="return-save" type="submit" size="sm" color="primary" disabled={saving}>
              {saving ? 'Kaydediliyor...' : 'Taslak Kaydet'}
            </CButton>
          </CCardFooter>
        </form>
      </CCard>

      {customerLookup && (
        <EntityLookupModal
          title="Müşteri Seçiniz"
          columns={partyLookupColumns}
          rows={customers}
          rowKey={row => row.id}
          searchText={row => [row.code, row.name].filter(Boolean).join(' ')}
          onClose={() => setCustomerLookup(false)}
          onConfirm={row => { setCustomerId(String(row.id)); setCustomerLookup(false); }}
        />
      )}

      {detailModal}
    </div>
  );
}
