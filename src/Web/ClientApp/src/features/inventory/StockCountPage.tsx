import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import {
  CButton,
  CCol,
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
import { CheckCircle2, ClipboardCheck, Eye, Plus, Trash2 } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { BarcodeScannerInput } from '../../shared/components/BarcodeScannerInput';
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
import { money } from '../../shared/utils/formatters';
import {
  getStockEntry,
  type LookupItem,
  type StockEntryCardLookup,
  type StockEntryDetail,
  type StockEntryLine,
  getStockEntryLookups,
  listStockEntries,
  postStockEntry,
  recordCountBatch,
} from './api/inventoryApi';

type Line = { key: string; stockCardId: number; code: string; name: string; countedQuantity: string };

type CountDocRow = {
  id: number;
  documentNo: string;
  documentDate: string;
  warehouseName: string;
  status: string;
  totalQuantity: number;
  postedStockQuantity: number;
  description?: string | null;
};

export function StockCountPage() {
  const { formDisplayMode } = useUiPreferences();
  const barcodeRef = useRef<HTMLInputElement>(null);
  const [viewMode, setViewMode] = useState<'list' | 'form'>('list');

  // Lookups & list
  const [warehouses, setWarehouses] = useState<LookupItem[]>([]);
  const [cards, setCards] = useState<StockEntryCardLookup[]>([]);
  const [rows, setRows] = useState<CountDocRow[]>([]);
  const [detail, setDetail] = useState<StockEntryDetail | null>(null);

  // List filters
  const [search, setSearch] = useState('');
  const [warehouseFilter, setWarehouseFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('all');
  const [dateFrom, setDateFrom] = useState('');
  const [dateTo, setDateTo] = useState('');

  // Form state
  const [warehouseId, setWarehouseId] = useState('');
  const [barcode, setBarcode] = useState('');
  const [selectedCardId, setSelectedCardId] = useState<number | null>(null);
  const [lines, setLines] = useState<Line[]>([]);

  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const [lookups, docs] = await Promise.all([
      getStockEntryLookups(),
      listStockEntries('CountDiff'),
    ]);
    setWarehouses(lookups.warehouses ?? []);
    setCards(lookups.stockCards ?? []);
    setWarehouseId(current => current || String(lookups.warehouses?.[0]?.id ?? ''));
    setRows((docs ?? []) as CountDocRow[]);
  };

  useEffect(() => {
    load().catch(reason => setError(errorText(reason)));
  }, []);

  const openNewForm = () => {
    setError('');
    setMessage('');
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
      if (current.some(line => line.stockCardId === card.id)) return current;
      return [...current, { key: `${card.id}-${Date.now()}`, stockCardId: card.id, code: card.code, name: card.name, countedQuantity: '0' }];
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
      const results = await recordCountBatch({
        warehouseId: Number(warehouseId),
        lines: lines.map(line => ({ stockCardId: line.stockCardId, countedQuantity: Number(line.countedQuantity || 0) })),
      });
      const draft = results.find(item => item.documentNo)?.documentNo;
      setMessage(draft ? `Taslak ${draft} kaydedildi. Stok henüz değişmedi.` : 'Sayım farkı yok.');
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

  const post = async (row: { id: number; documentNo: string }) => {
    setError('');
    setMessage('');
    try {
      await postStockEntry(row.id);
      setMessage(`${row.documentNo} işlendi. Stok güncellendi.`);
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
      if (warehouseFilter && row.warehouseName !== warehouseFilter) return false;
      if (statusFilter !== 'all' && row.status !== statusFilter) return false;
      if (dateFrom && String(row.documentDate).slice(0, 10) < dateFrom) return false;
      if (dateTo && String(row.documentDate).slice(0, 10) > dateTo) return false;
      if (!needle) return true;
      return [row.documentNo, row.warehouseName, row.description]
        .filter(Boolean)
        .some(value => String(value).toLocaleLowerCase('tr-TR').includes(needle));
    });
  }, [rows, search, warehouseFilter, statusFilter, dateFrom, dateTo]);

  const activeFilters = useMemo<ErpActiveFilterChip[]>(() => {
    const chips: ErpActiveFilterChip[] = [];
    if (warehouseFilter) {
      chips.push({ key: 'warehouse', label: `Depo: ${warehouseFilter}`, onRemove: () => setWarehouseFilter('') });
    }
    if (statusFilter !== 'all') {
      chips.push({
        key: 'status',
        label: `Durum: ${statusFilter === 'Posted' ? 'İşlendi' : 'Taslak'}`,
        onRemove: () => setStatusFilter('all'),
      });
    }
    if (dateFrom) {
      chips.push({ key: 'dateFrom', label: `Başlangıç: ${dateFrom}`, onRemove: () => setDateFrom('') });
    }
    if (dateTo) {
      chips.push({ key: 'dateTo', label: `Bitiş: ${dateTo}`, onRemove: () => setDateTo('') });
    }
    return chips;
  }, [warehouseFilter, statusFilter, dateFrom, dateTo]);

  const resetFilters = () => {
    setWarehouseFilter('');
    setStatusFilter('all');
    setDateFrom('');
    setDateTo('');
  };

  const columns = useMemo<ErpListColumn<CountDocRow>[]>(() => [
    {
      key: 'documentNo',
      label: 'Belge No',
      locked: true,
      render: row => <span className="font-monospace fw-semibold">{row.documentNo}</span>,
      sortValue: row => row.documentNo,
      filter: { type: 'text', value: row => row.documentNo },
    },
    {
      key: 'documentDate',
      label: 'Tarih',
      render: row => <span className="font-monospace">{String(row.documentDate).slice(0, 10)}</span>,
      sortValue: row => String(row.documentDate).slice(0, 10),
      filter: { type: 'text', value: row => String(row.documentDate).slice(0, 10) },
    },
    {
      key: 'warehouseName',
      label: 'Depo',
      render: row => row.warehouseName,
      sortValue: row => row.warehouseName,
      filter: { type: 'text', value: row => row.warehouseName },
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
      sortValue: row => (row.status === 'Posted' ? 'İşlendi' : 'Taslak'),
      filter: {
        type: 'select',
        options: [
          { value: 'Draft', label: 'Taslak' },
          { value: 'Posted', label: 'İşlendi' },
        ],
        value: row => row.status,
      },
    },
    {
      key: 'totalQuantity',
      label: 'Fark Miktarı',
      align: 'end',
      render: row => <span className="font-monospace">{row.totalQuantity}</span>,
      sortValue: row => row.totalQuantity,
    },
    {
      key: 'postedStockQuantity',
      label: 'İşlenen Stok',
      align: 'end',
      render: row => <span className="font-monospace">{row.postedStockQuantity}</span>,
      sortValue: row => row.postedStockQuantity,
    },
  ], []);

  const rowActions = (row: CountDocRow): ErpRowActionItem[] => {
    const items: ErpRowActionItem[] = [
      {
        key: 'inspect',
        label: 'İncele',
        icon: <Eye size={14} />,
        onClick: () => openDetail(row.id),
      },
    ];
    if (row.status === 'Draft') {
      items.push(
        { type: 'divider', key: 'div-post' },
        {
          key: 'post',
          label: 'Onayla / İşle',
          icon: <CheckCircle2 size={14} />,
          onClick: () => post(row),
        },
      );
    }
    return items;
  };

  const detailModal = (
    <ErpQuickModal
      visible={Boolean(detail)}
      title={detail?.documentNo ?? 'Sayım Belgesi'}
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
        <ErpListView<CountDocRow>
          storageKey="tasko.cols.stockCount"
          tableId="stock-count-list"
          searchId="stock-count-search"
          icon={<ClipboardCheck size={18} />}
          title="Sayım Farkı Fişleri"
          subtitle={`${filteredRows.length} belge · Depo stok sayım ve fark fişleri`}
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Belge no veya depo ara..."
          onSearchChange={setSearch}
          activeFilters={activeFilters}
          onResetFilters={resetFilters}
          headerActions={(
            <CButton type="button" size="sm" color="primary" onClick={openNewForm}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Sayım</span>
            </CButton>
          )}
          drawerFilters={(
            <>
              <div>
                <CFormLabel htmlFor="count-filter-warehouse">Depo</CFormLabel>
                <CFormSelect
                  id="count-filter-warehouse"
                  size="sm"
                  value={warehouseFilter}
                  onChange={event => setWarehouseFilter(event.target.value)}
                >
                  <option value="">Tüm Depolar</option>
                  {warehouseNames.map(name => (
                    <option key={name} value={name}>{name}</option>
                  ))}
                </CFormSelect>
              </div>
              <div>
                <CFormLabel htmlFor="count-filter-status">Durum</CFormLabel>
                <CFormSelect
                  id="count-filter-status"
                  size="sm"
                  value={statusFilter}
                  onChange={event => setStatusFilter(event.target.value)}
                >
                  <option value="all">Tümü</option>
                  <option value="Draft">Taslak</option>
                  <option value="Posted">İşlendi</option>
                </CFormSelect>
              </div>
              <CRow className="g-2">
                <CCol xs={6}>
                  <CFormLabel htmlFor="count-filter-from">Başlangıç</CFormLabel>
                  <CFormInput
                    id="count-filter-from"
                    type="date"
                    size="sm"
                    value={dateFrom}
                    onChange={event => setDateFrom(event.target.value)}
                  />
                </CCol>
                <CCol xs={6}>
                  <CFormLabel htmlFor="count-filter-to">Bitiş</CFormLabel>
                  <CFormInput
                    id="count-filter-to"
                    type="date"
                    size="sm"
                    value={dateTo}
                    onChange={event => setDateTo(event.target.value)}
                  />
                </CCol>
              </CRow>
            </>
          )}
          columns={columns}
          rows={filteredRows}
          rowKey={row => row.id}
          exportFileName="sayim-fisleri"
          rowActions={rowActions}
          emptyText="Henüz sayım farkı fişi yok."
        />
      )}

      <ErpFormShell
        visible={viewMode === 'form'}
        icon={<ClipboardCheck size={18} />}
        breadcrumb={['Stok Yönetimi', 'Sayım Farkı Fişleri']}
        title="Yeni Stok Sayımı"
        subtitle="Depoyu seçin, ürünleri barkodla veya kodla ekleyip sayılan miktarları girin."
        statusBadge={{ tone: 'warning', label: 'Taslak' }}
        error={viewMode === 'form' ? error : ''}
        formId="count-form"
        saveButtonId="count-save"
        saveLabel="Kaydet"
        saving={saving}
        onClose={() => setViewMode('list')}
        onSubmit={submit}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <CRow className="g-3 align-items-end">
              <CCol md={4}>
                <CFormLabel htmlFor="count-warehouse">Depo</CFormLabel>
                <CFormSelect
                  id="count-warehouse"
                  size="sm"
                  value={warehouseId}
                  onChange={event => setWarehouseId(event.target.value)}
                >
                  {warehouses.map(warehouse => (
                    <option key={warehouse.id} value={warehouse.id}>{warehouse.title}</option>
                  ))}
                </CFormSelect>
              </CCol>
              <CCol md={8}>
                <div className="d-flex align-items-end gap-2">
                  <div className="flex-grow-1">
                    <BarcodeScannerInput
                      id="count-barcode"
                      inputRef={barcodeRef}
                      value={barcode}
                      selectedId={selectedCardId}
                      onChange={value => { setBarcode(value); setSelectedCardId(null); }}
                      onCreated={card => { setBarcode(card.barcode || card.code); setSelectedCardId(card.id); }}
                    />
                  </div>
                  <CButton
                    type="button"
                    size="sm"
                    color="primary"
                    className="text-nowrap mb-0"
                    onClick={addLine}
                  >
                    <Plus size={14} className="me-1" />
                    Satıra Ekle
                  </CButton>
                </div>
              </CCol>
            </CRow>

            <CTable hover responsive className="tasko-cui-table mb-0">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell style={{ width: '150px' }}>Kod</CTableHeaderCell>
                  <CTableHeaderCell>Ürün</CTableHeaderCell>
                  <CTableHeaderCell style={{ width: '150px' }}>Sayılan Miktar</CTableHeaderCell>
                  <CTableHeaderCell className="text-end" style={{ width: '48px' }}></CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {lines.length === 0 && (
                  <CTableRow>
                    <CTableDataCell colSpan={4} className="text-center text-body-secondary py-4">
                      Sayım satırı eklemek için yukarıdan ürün seçin veya barkod okutun.
                    </CTableDataCell>
                  </CTableRow>
                )}
                {lines.map(line => (
                  <CTableRow key={line.key}>
                    <CTableDataCell className="font-monospace">{line.code}</CTableDataCell>
                    <CTableDataCell className="fw-semibold">{line.name}</CTableDataCell>
                    <CTableDataCell>
                      <CFormInput
                        aria-label="Sayılan miktar"
                        type="number"
                        size="sm"
                        min="0"
                        step="any"
                        value={line.countedQuantity}
                        onChange={event => setLines(current => current.map(item => (item.key === line.key ? { ...item, countedQuantity: event.target.value } : item)))}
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
          </div>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-2 small text-body-secondary">
            <p className="mb-0">
              Sayım kaydedildiğinde mevcut depo stoğu ile sayılan miktar arasındaki fark için <strong>Taslak</strong> sayım farkı fişi oluşturulur.
            </p>
            <p className="mb-0">
              Stok bakiyesi, taslak belge listeden <strong>Onayla / İşle</strong> ile onaylandığında güncellenir. Toplam satır: <strong>{lines.length}</strong>.
            </p>
          </div>
        )}
      />

      {detailModal}
    </>
  );
}
