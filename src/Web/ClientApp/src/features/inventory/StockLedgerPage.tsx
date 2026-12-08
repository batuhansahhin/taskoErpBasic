import { useEffect, useState } from 'react';
import { CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { ClipboardList, FileSpreadsheet, Package } from 'lucide-react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { errorText } from '../../shared/api/httpClient';
import { type ErpActiveFilterChip, type ErpListColumn, ErpListView, ErpStatusBadge } from '../../shared/components/coreui';
import { isString, usePreference } from '../../shared/storage/preferences';
import {
  type LookupItem,
  type SalesChannel,
  type StockDocumentType,
  type StockLedgerItem,
  type StockLedgerPage as LedgerPage,
  getStockEntryLookups,
  getStockLedger,
} from './api/inventoryApi';

const PAGE_SIZE = 50;

const typeLabels: Partial<Record<StockDocumentType, string>> = {
  ManualEntry: 'Mal Girişi',
  OpeningEntry: 'Devir',
  OtherIn: 'Diğer Giriş',
  ReturnIn: 'İade',
  ManualOut: 'Manuel Çıkış',
  InternalConsumption: 'İşletme İçi Sarf',
  OtherOut: 'Diğer Çıkış',
  WasteOut: 'Fire',
  CountDiff: 'Sayım',
  Transfer: 'Depo Transferi',
  MarketplaceSale: 'Pazaryeri Kargo',
  B2BSale: 'Bayi Satışı',
};

const channelLabels: Record<SalesChannel, string> = {
  Store: 'Mağaza',
  Trendyol: 'Trendyol',
  Hepsiburada: 'Hepsiburada',
  Ciceksepeti: 'Çiçeksepeti',
  B2C: 'B2C',
  B2B: 'Bayi',
};

const filterChannels: SalesChannel[] = ['Store', 'Trendyol', 'Hepsiburada', 'Ciceksepeti', 'B2C', 'B2B'];

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 4 });
}

export function StockLedgerPage() {
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [warehouses, setWarehouses] = useState<LookupItem[]>([]);
  const [search, setSearch] = useState('');
  const [from, setFrom] = usePreference('filters.stockLedger.from', '', isString);
  const [to, setTo] = usePreference('filters.stockLedger.to', '', isString);
  const [documentType, setDocumentType] = usePreference('filters.stockLedger.documentType', '', isString);
  const [channel, setChannel] = usePreference('filters.stockLedger.channel', '', isString);
  const [warehouseId, setWarehouseId] = usePreference('filters.stockLedger.warehouse', '', isString);
  const [page, setPage] = useState<LedgerPage>({ items: [], page: 1, pageSize: PAGE_SIZE, totalCount: 0 });
  const [error, setError] = useState('');

  useEffect(() => {
    const depo = searchParams.get('depo');
    if (depo) setWarehouseId(depo);
    getStockEntryLookups()
      .then(lookups => setWarehouses(lookups.warehouses))
      .catch(reason => setError(errorText(reason)));
    // Yalnız ilk açılışta URL'deki depo filtresi uygulanır.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const load = (nextPage: number) => {
    const params = new URLSearchParams({ page: String(nextPage), pageSize: String(PAGE_SIZE) });
    const filters: Record<string, string> = { from, to, documentType, channel, warehouseId, search: search.trim() };
    Object.entries(filters).forEach(([key, value]) => {
      if (value) params.set(key, value);
    });
    getStockLedger(params.toString())
      .then(result => {
        setPage(result);
        setError('');
      })
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    const timer = window.setTimeout(() => load(1), 250);
    return () => window.clearTimeout(timer);
    // load filtre state'inden türetilir; filtre değişince ilk sayfadan yeniden çekilir.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [from, to, documentType, channel, warehouseId, search]);

  const warehouseName = warehouses.find(item => String(item.id) === warehouseId)?.title ?? warehouseId;
  const activeFilters: ErpActiveFilterChip[] = [];
  if (from) activeFilters.push({ key: 'from', label: `Başlangıç: ${from}`, onRemove: () => setFrom('') });
  if (to) activeFilters.push({ key: 'to', label: `Bitiş: ${to}`, onRemove: () => setTo('') });
  if (documentType) {
    activeFilters.push({ key: 'type', label: `Belge: ${typeLabels[documentType as StockDocumentType] ?? documentType}`, onRemove: () => setDocumentType('') });
  }
  if (channel) {
    activeFilters.push({ key: 'channel', label: `Kanal: ${channelLabels[channel as SalesChannel] ?? channel}`, onRemove: () => setChannel('') });
  }
  if (warehouseId) activeFilters.push({ key: 'warehouse', label: `Depo: ${warehouseName}`, onRemove: () => setWarehouseId('') });

  const resetFilters = () => {
    setFrom('');
    setTo('');
    setDocumentType('');
    setChannel('');
    setWarehouseId('');
  };

  const columns: ErpListColumn<StockLedgerItem>[] = [
    { key: 'date', label: 'Tarih', locked: true, render: row => row.documentDate },
    { key: 'documentNo', label: 'Belge', locked: true, render: row => <span className="tasko-code-link">{row.documentNo}</span> },
    { key: 'type', label: 'Tür', render: row => typeLabels[row.documentType] ?? row.documentType },
    { key: 'channel', label: 'Kanal', render: row => (row.channel ? channelLabels[row.channel] ?? row.channel : '—') },
    { key: 'warehouse', label: 'Depo', render: row => row.warehouseName },
    { key: 'product', label: 'Ürün', render: row => <><span className="font-monospace">{row.code}</span> <strong>{row.name}</strong></> },
    {
      key: 'direction',
      label: 'Yön',
      render: row => (
        <ErpStatusBadge
          tone={row.direction > 0 ? 'success' : row.direction < 0 ? 'danger' : 'secondary'}
          label={row.direction > 0 ? 'Giriş' : row.direction < 0 ? 'Çıkış' : 'Kayıt'}
        />
      ),
    },
    { key: 'quantity', label: 'Miktar', align: 'end', render: row => money(row.signedQuantity) },
    { key: 'unitCost', label: 'Birim Maliyet', align: 'end', render: row => money(row.unitCost) },
    { key: 'unitPrice', label: 'Satış Fiyatı', align: 'end', defaultHidden: true, render: row => money(row.unitPrice) },
    { key: 'deduction', label: 'Kesinti', align: 'end', defaultHidden: true, render: row => money(row.channelDeduction) },
    { key: 'netProfit', label: 'Net Kâr', align: 'end', render: row => money(row.netProfit) },
  ];

  return (
    <ErpListView
      storageKey="stockLedger"
      tableId="ledger-results"
      searchId="ledger-search"
      icon={<ClipboardList size={20} strokeWidth={2.1} />}
      title="Stok Hareketleri"
      subtitle="Tüm stok belgelerinin satır bazında giriş/çıkış dökümü"
      error={error}
      searchValue={search}
      searchPlaceholder="Ürün adı, kodu veya barkodu ara..."
      onSearchChange={setSearch}
      activeFilters={activeFilters}
      onResetFilters={resetFilters}
      drawerFilters={(
        <>
          <div>
            <CFormLabel htmlFor="ledger-from">Başlangıç</CFormLabel>
            <CFormInput id="ledger-from" type="date" size="sm" value={from} onChange={event => setFrom(event.target.value)} />
          </div>
          <div>
            <CFormLabel htmlFor="ledger-to">Bitiş</CFormLabel>
            <CFormInput id="ledger-to" type="date" size="sm" value={to} onChange={event => setTo(event.target.value)} />
          </div>
          <div>
            <CFormLabel htmlFor="ledger-type">Belge Türü</CFormLabel>
            <CFormSelect id="ledger-type" size="sm" value={documentType} onChange={event => setDocumentType(event.target.value)}>
              <option value="">Tümü</option>
              {Object.entries(typeLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
            </CFormSelect>
          </div>
          <div>
            <CFormLabel htmlFor="ledger-channel">Kanal</CFormLabel>
            <CFormSelect id="ledger-channel" size="sm" value={channel} onChange={event => setChannel(event.target.value)}>
              <option value="">Tümü</option>
              {filterChannels.map(value => <option key={value} value={value}>{channelLabels[value]}</option>)}
            </CFormSelect>
          </div>
          <div>
            <CFormLabel htmlFor="ledger-warehouse">Depo</CFormLabel>
            <CFormSelect id="ledger-warehouse" size="sm" value={warehouseId} onChange={event => setWarehouseId(event.target.value)}>
              <option value="">Tümü</option>
              {warehouses.map(item => <option key={item.id} value={item.id}>{item.title}</option>)}
            </CFormSelect>
          </div>
        </>
      )}
      columns={columns}
      rows={page.items}
      rowKey={row => row.lineId}
      emptyText="Hareket bulunamadı."
      serverPaging={{ page: page.page, pageSize: page.pageSize, totalCount: page.totalCount, onPageChange: load }}
      rowActions={row => [
        {
          key: 'card',
          label: 'Stok Kartını İncele',
          icon: <Package size={14} aria-hidden="true" />,
          onClick: () => navigate(`${panelPath('/stok/kartlar')}?kart=${row.stockCardId}`),
        },
        {
          key: 'statement',
          label: 'Stok Ekstresi',
          icon: <FileSpreadsheet size={14} aria-hidden="true" />,
          onClick: () => navigate(`${panelPath('/raporlar/ekstre')}?kart=${row.stockCardId}`),
        },
      ]}
    />
  );
}
