import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  CBadge,
  CButton,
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
import { CheckCircle2, Eye, Plus, RotateCcw, Search } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { EntityLookupModal, type LookupColumn } from '../../shared/components/EntityLookupModal';
import {
  type ErpActiveFilterChip,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
  ErpQuickModal,
  type ErpRowActionItem,
  ErpStatusBadge,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import { money, todayInput } from '../../shared/utils/formatters';
import {
  getStockEntry,
  type LookupItem,
  type StockEntryDetail,
  type StockEntryLine,
  getStockEntryLookups,
  listStockEntries,
  postStockEntry,
} from './api/inventoryApi';
import {
  createSaleReturn,
  getSaleReturnSource,
  listReturnableSales,
  type ReturnableSale,
  type SaleReturnSource,
} from './api/saleReturnApi';

const saleLookupColumns: LookupColumn<ReturnableSale>[] = [
  { key: 'documentNo', title: 'Satış Belgesi', value: row => row.documentNo },
  { key: 'documentDate', title: 'Tarih', value: row => String(row.documentDate).slice(0, 10) },
  { key: 'channel', title: 'Kanal', value: row => row.channel },
  { key: 'orderNumber', title: 'Sipariş No', value: row => row.orderNumber ?? '' },
  { key: 'customerName', title: 'Müşteri', value: row => row.customerName },
  { key: 'total', title: 'Tutar', align: 'end', value: row => Number(row.total), render: row => money(row.total) },
];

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

export function ReturnProcessingPage() {
  const { formDisplayMode } = useUiPreferences();
  const [viewMode, setViewMode] = useState<'list' | 'form'>('list');

  const [warehouses, setWarehouses] = useState<LookupItem[]>([]);
  const [rows, setRows] = useState<ReturnDocRow[]>([]);
  const [detail, setDetail] = useState<StockEntryDetail | null>(null);

  // List filters
  const [search, setSearch] = useState('');
  const [kindFilter, setKindFilter] = useState('all');
  const [warehouseFilter, setWarehouseFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('all');
  const [dateFrom, setDateFrom] = useState('');
  const [dateTo, setDateTo] = useState('');

  // Form state: iade bir satış belgesine bağlanır (Sprint 9.1).
  const [warehouseId, setWarehouseId] = useState('');
  const [date, setDate] = useState(todayInput);
  const [saleSearch, setSaleSearch] = useState('');
  const [sales, setSales] = useState<ReturnableSale[]>([]);
  const [saleLookup, setSaleLookup] = useState(false);
  const [source, setSource] = useState<SaleReturnSource | null>(null);
  const [quantities, setQuantities] = useState<Record<number, string>>({});
  const [damaged, setDamaged] = useState(false);
  const [note, setNote] = useState('');

  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const [lookups, returnInDocs, wasteDocs] = await Promise.all([
      getStockEntryLookups(),
      listStockEntries('ReturnIn'),
      listStockEntries('WasteOut'),
    ]);
    setWarehouses(lookups.warehouses ?? []);
    const combined: ReturnDocRow[] = [
      ...(returnInDocs ?? []).map(doc => ({ ...doc, returnKind: 'ReturnIn' as const })),
      ...(wasteDocs ?? []).map(doc => ({ ...doc, returnKind: 'WasteOut' as const })),
    ].sort((a, b) => b.id - a.id);
    setRows(combined);
  };

  useEffect(() => {
    load().catch(reason => setError(errorText(reason)));
  }, []);

  // Vitrin siparişindeki "İadeyi Al" satış belgesi numarasıyla gelir: form o satışla açılır.
  const [searchParams, setSearchParams] = useSearchParams();
  useEffect(() => {
    const saleNo = searchParams.get('satis');
    if (!saleNo) return;
    setSearchParams({}, { replace: true });
    openNewForm();
    setSaleSearch(saleNo);
    listReturnableSales(saleNo)
      .then(found => {
        const exact = found.find(sale => sale.documentNo === saleNo);
        if (exact) return pickSale(exact.id);
        setSales(found);
        setSaleLookup(true);
        return undefined;
      })
      .catch(reason => setError(errorText(reason)));
  }, [searchParams]);

  const openNewForm = () => {
    setError('');
    setMessage('');
    setDate(todayInput());
    setDamaged(false);
    setNote('');
    setSaleSearch('');
    setSource(null);
    setQuantities({});
    setViewMode('form');
  };

  const pickSale = async (saleId: number) => {
    setError('');
    setSaleLookup(false);
    try {
      const loaded = await getSaleReturnSource(saleId);
      setSource(loaded);
      setWarehouseId(String(loaded.warehouseId));
      setQuantities({});
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const findSale = async () => {
    setError('');
    try {
      const found = await listReturnableSales(saleSearch);
      if (found.length === 1) {
        await pickSale(found[0].id);
        return;
      }
      setSales(found);
      setSaleLookup(true);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const returnLines = (source?.lines ?? [])
    .map(line => ({ stockCardId: line.stockCardId, quantity: Number(quantities[line.stockCardId] || 0) }))
    .filter(line => line.quantity > 0);
  const returnTotal = (source?.lines ?? [])
    .reduce((sum, line) => sum + Number(quantities[line.stockCardId] || 0) * line.unitPrice, 0);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (!source) {
      setError('Önce iade alınacak satış belgesini seçin.');
      return;
    }
    if (!returnLines.length) {
      setError('En az bir satırda iade miktarı girin.');
      return;
    }
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const result = await createSaleReturn({
        saleDocumentId: source.saleDocumentId,
        warehouseId: warehouseId ? Number(warehouseId) : null,
        documentDate: date,
        isDamaged: damaged,
        note: note.trim() || null,
        lines: returnLines,
      });
      const parts = [`${result.documentNo} işlendi; stok güncellendi.`];
      if (result.credit > 0) parts.push(`Müşteriye ${money(result.credit)} iade alacağı yazıldı.`);
      if (result.commissionRefund > 0) parts.push(`Pazaryeri kesintisinden ${money(result.commissionRefund)} geri döndü.`);
      setMessage(parts.join(' '));
      setSource(null);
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

  const showList = viewMode === 'list' || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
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
          rowActions={rowActions}
          emptyText="Henüz iade fişi yok."
        />
      )}

      <ErpFormShell
        visible={viewMode === 'form'}
        icon={<RotateCcw size={18} />}
        breadcrumb={['Stok Yönetimi', 'İade İşlemleri']}
        title="Satıştan İade"
        subtitle="İade bir satış belgesine bağlanır; satılandan fazlası iade alınamaz. Tutar satışın müşterisine iade alacağı olarak yazılır."
        statusBadge={{ tone: 'info', label: 'Yeni' }}
        error={viewMode === 'form' ? error : ''}
        formId="return-form"
        saveButtonId="return-save"
        saveLabel="İadeyi İşle"
        saving={saving}
        onClose={() => setViewMode('list')}
        onSubmit={submit}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <div className="d-flex align-items-end gap-2">
              <div className="flex-grow-1">
                <CFormLabel htmlFor="return-sale-search">Satış belgesi</CFormLabel>
                <CFormInput
                  id="return-sale-search"
                  size="sm"
                  value={saleSearch}
                  placeholder="Belge no, sipariş no veya müşteri; boş bırakıp Bul ile son satışları listeleyin"
                  onChange={event => setSaleSearch(event.target.value)}
                  onKeyDown={event => { if (event.key === 'Enter') { event.preventDefault(); void findSale(); } }}
                />
              </div>
              <CButton id="return-sale-find" type="button" size="sm" color="primary" className="text-nowrap" onClick={() => void findSale()}>
                <Search size={14} className="me-1" aria-hidden="true" />
                Bul
              </CButton>
            </div>

            {source && (
              <div className="small d-flex flex-wrap gap-3" id="return-sale-info">
                <span><strong>{source.documentNo}</strong> · {String(source.documentDate).slice(0, 10)}</span>
                {source.orderNumber && <span>Sipariş: {source.orderNumber}</span>}
                <span>Müşteri: {source.customerName ?? 'Cariye yazılmamış satış'}</span>
                <span>Satış: {money(source.chargedTotal)}</span>
                {source.creditedSoFar > 0 && <span>Önceki iadeler: {money(source.creditedSoFar)}</span>}
              </div>
            )}

            <CRow className="g-3 align-items-end">
              <CCol md={4}>
                <CFormLabel htmlFor="return-date">Tarih</CFormLabel>
                <CFormInput id="return-date" type="date" size="sm" value={date} onChange={event => setDate(event.target.value)} required />
              </CCol>
              <CCol md={5}>
                <CFormLabel htmlFor="return-warehouse">Depo</CFormLabel>
                <CFormSelect id="return-warehouse" size="sm" value={warehouseId} onChange={event => setWarehouseId(event.target.value)}>
                  {warehouses.map(warehouse => <option key={warehouse.id} value={warehouse.id}>{warehouse.title}</option>)}
                </CFormSelect>
              </CCol>
              <CCol md={3} className="pb-1">
                <CFormCheck
                  id="return-damaged"
                  label="Hasarlı (fireye çıkar)"
                  checked={damaged}
                  onChange={event => setDamaged(event.target.checked)}
                />
              </CCol>
            </CRow>

            <CTable hover responsive className="tasko-cui-table mb-0" id="return-lines">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell style={{ width: '130px' }}>Kod</CTableHeaderCell>
                  <CTableHeaderCell>Ürün</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Satılan</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">İade Edilen</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Kalan</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Birim Tutar</CTableHeaderCell>
                  <CTableHeaderCell style={{ width: '130px' }}>İade Miktarı</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {!source && (
                  <CTableRow>
                    <CTableDataCell colSpan={7} className="text-center text-body-secondary py-4">
                      İade satırları için satış belgesini bulun.
                    </CTableDataCell>
                  </CTableRow>
                )}
                {source?.lines.map(line => (
                  <CTableRow key={line.stockCardId}>
                    <CTableDataCell className="font-monospace">{line.code}</CTableDataCell>
                    <CTableDataCell className="fw-semibold">
                      {line.name}
                      {line.isService && <CBadge color="secondary" className="ms-2">Hizmet</CBadge>}
                    </CTableDataCell>
                    <CTableDataCell className="text-end font-monospace">{line.sold}</CTableDataCell>
                    <CTableDataCell className="text-end font-monospace">{line.returned}</CTableDataCell>
                    <CTableDataCell className="text-end font-monospace">{line.remaining}</CTableDataCell>
                    <CTableDataCell className="text-end font-monospace">{money(line.unitPrice)}</CTableDataCell>
                    <CTableDataCell>
                      <CFormInput
                        aria-label={`${line.code} iade miktarı`}
                        type="number"
                        size="sm"
                        min="0"
                        max={line.remaining}
                        step="any"
                        disabled={line.remaining <= 0}
                        value={quantities[line.stockCardId] ?? ''}
                        onChange={event => setQuantities(current => ({ ...current, [line.stockCardId]: event.target.value }))}
                      />
                    </CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
            {source && (
              <div className="text-end small">İade tutarı (yaklaşık): <strong>{money(returnTotal)}</strong></div>
            )}
          </div>
        )}
        detailTab={(
          <CRow className="g-3">
            <CCol md={12}>
              <CFormLabel htmlFor="return-note">Açıklama</CFormLabel>
              <CFormInput id="return-note" size="sm" maxLength={200} value={note} onChange={event => setNote(event.target.value)} />
              <small className="text-body-secondary">Para iadesi (kasa veya banka çıkışı) Finans Fişleri'nden yapılır.</small>
            </CCol>
          </CRow>
        )}
      />

      {saleLookup && (
        <EntityLookupModal<ReturnableSale>
          title="Satış Belgesi Seçiniz"
          columns={saleLookupColumns}
          rows={sales}
          rowKey={row => row.id}
          searchText={row => [row.documentNo, row.orderNumber, row.customerName, row.channel].filter(Boolean).join(' ')}
          onClose={() => setSaleLookup(false)}
          onConfirm={row => void pickSale(row.id)}
        />
      )}

      {detailModal}
    </>
  );
}
