import { type FormEvent, type ReactNode, useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useAuth } from '../../components/api-authorization/AuthContext';
import { panelPath } from '../../app/surfaces';
import {
  CBadge,
  CButton,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Boxes, Download, FileSpreadsheet, ScrollText, TrendingUp, Users } from 'lucide-react';
import { listStockCards } from '../inventory/api/inventoryApi';
import { errorText } from '../../shared/api/httpClient';
import { ErpListView, ErpQuickModal, type ErpActiveFilterChip, type ErpListColumn } from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import {
  downloadReport,
  getCustomerBalances,
  getCustomerExtract,
  getInventoryReport,
  getSalesProfit,
  getStockExtract,
  getSupplierBalances,
  getSupplierExtract,
  type CustomerExtract,
  type InventoryReport,
  type ProfitReport,
  type SalesChannelGroup,
  type StockExtract,
} from './api/reportsApi';

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 4 });
}

function qty(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { maximumFractionDigits: 4 });
}

function day(value: string) {
  return value ? new Date(value).toLocaleDateString('tr-TR') : '';
}

function contains(term: string, ...values: (string | null | undefined)[]) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return values.some(value => (value ?? '').toLocaleLowerCase('tr-TR').includes(needle));
}

function DateFilters({ from, to, onFrom, onTo, idPrefix }: { from: string; to: string; onFrom: (value: string) => void; onTo: (value: string) => void; idPrefix: string }) {
  return (
    <div className="row g-2">
      <div className="col-6">
        <CFormLabel htmlFor={`${idPrefix}-from`}>Başlangıç</CFormLabel>
        <CFormInput id={`${idPrefix}-from`} size="sm" type="date" value={from} onChange={event => onFrom(event.target.value)} />
      </div>
      <div className="col-6">
        <CFormLabel htmlFor={`${idPrefix}-to`}>Bitiş</CFormLabel>
        <CFormInput id={`${idPrefix}-to`} size="sm" type="date" value={to} onChange={event => onTo(event.target.value)} />
      </div>
    </div>
  );
}

function dateChips(from: string, to: string, clearFrom: () => void, clearTo: () => void): ErpActiveFilterChip[] {
  return [
    ...(from ? [{ key: 'from', label: `Başlangıç: ${day(from)}`, onRemove: clearFrom }] : []),
    ...(to ? [{ key: 'to', label: `Bitiş: ${day(to)}`, onRemove: clearTo }] : []),
  ];
}

function Summary({ children }: { children: ReactNode }) {
  return <div className="d-inline-flex flex-wrap align-items-center gap-2 small">{children}</div>;
}

function SummaryBadge({ children }: { children: ReactNode }) {
  return <CBadge color="secondary" className="fw-normal">{children}</CBadge>;
}

function ExportButton({ onClick, disabled, label = 'Excel (.xlsx)' }: { onClick: () => void; disabled?: boolean; label?: string }) {
  return (
    <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={disabled} onClick={onClick}>
      <Download size={14} aria-hidden="true" />
      <span>{label}</span>
    </CButton>
  );
}

type StockExtractLine = StockExtract['lines'][number];

export function StockExtractPage() {
  const [params] = useSearchParams();
  const [cards, setCards] = useState<{ id: number; code: string; name: string }[]>([]);
  const [stockCardId, setStockCardId] = useState(() => params.get('kart') ?? '');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [search, setSearch] = useState('');
  const [report, setReport] = useState<StockExtract | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    listStockCards().then(setCards).catch(reason => setError(errorText(reason)));
  }, []);

  useEffect(() => {
    const card = params.get('kart');
    if (card) setStockCardId(card);
  }, [params]);

  useEffect(() => {
    if (!stockCardId) {
      setReport(null);
      return;
    }
    setError('');
    getStockExtract(Number(stockCardId), from, to).then(setReport).catch(reason => setError(errorText(reason)));
  }, [stockCardId, from, to]);

  const cardLabel = cards.find(card => String(card.id) === stockCardId);
  const activeFilters: ErpActiveFilterChip[] = [
    ...(stockCardId ? [{ key: 'card', label: `Ürün: ${cardLabel ? `${cardLabel.code} — ${cardLabel.name}` : stockCardId}`, onRemove: () => setStockCardId('') }] : []),
    ...dateChips(from, to, () => setFrom(''), () => setTo('')),
  ];

  const columns: ErpListColumn<StockExtractLine>[] = [
    { key: 'date', label: 'Tarih', locked: true, render: line => day(line.documentDate), sortValue: line => line.documentDate, filter: { type: 'text', value: line => day(line.documentDate) } },
    { key: 'document', label: 'Fiş', locked: true, render: line => <span className="tasko-code-link">{line.documentNo}</span>, sortValue: line => line.documentNo, filter: { type: 'text', value: line => line.documentNo } },
    { key: 'type', label: 'Tür', render: line => line.documentTitle, sortValue: line => line.documentTitle, filter: { type: 'text', value: line => line.documentTitle } },
    { key: 'warehouse', label: 'Depo', render: line => line.warehouseName, sortValue: line => line.warehouseName, filter: { type: 'text', value: line => line.warehouseName } },
    { key: 'in', label: 'Giriş', align: 'end', render: line => (line.inQuantity ? qty(line.inQuantity) : '—'), sortValue: line => line.inQuantity },
    { key: 'out', label: 'Çıkış', align: 'end', render: line => (line.outQuantity ? qty(line.outQuantity) : '—'), sortValue: line => line.outQuantity },
    { key: 'cost', label: 'Birim Maliyet', align: 'end', render: line => money(line.unitCost), sortValue: line => line.unitCost },
    { key: 'balance', label: 'Bakiye', align: 'end', render: line => <strong>{qty(line.balance)}</strong>, sortValue: line => line.balance },
  ];

  return (
    <ErpListView
      storageKey="reportStockExtract"
      tableId="report-extract-table"
      searchId="report-extract-search"
      icon={<ScrollText size={20} strokeWidth={2.1} />}
      title="Ürün Ekstresi"
      subtitle={report ? `${report.code} — ${report.name}` : 'Ürün bazında giriş, çıkış ve bakiye hareketleri'}
      error={error}
      searchValue={search}
      searchPlaceholder="Fiş, tür veya depo ara..."
      onSearchChange={setSearch}
      drawerFilters={(
        <>
          <div>
            <CFormLabel htmlFor="report-product">Ürün</CFormLabel>
            <CFormSelect id="report-product" size="sm" value={stockCardId} onChange={event => setStockCardId(event.target.value)}>
              <option value="">Seçin</option>
              {cards.map(card => <option key={card.id} value={String(card.id)}>{card.code} — {card.name}</option>)}
            </CFormSelect>
          </div>
          <DateFilters idPrefix="report-extract" from={from} to={to} onFrom={setFrom} onTo={setTo} />
        </>
      )}
      activeFilters={activeFilters}
      onResetFilters={() => { setFrom(''); setTo(''); }}
      headerActions={(
        <ExportButton
          disabled={!stockCardId}
          onClick={() => downloadReport(`/api/Reports/stock-extract.xlsx?stockCardId=${stockCardId}&from=${from}&to=${to}`, 'urun-ekstresi.xlsx').catch(reason => setError(errorText(reason)))}
        />
      )}
      toolbar={report && (
        <Summary>
          <SummaryBadge>Açılış {qty(report.openingBalance)}</SummaryBadge>
          <SummaryBadge>Kapanış {qty(report.closingBalance)}</SummaryBadge>
        </Summary>
      )}
      columns={columns}
      rows={(report?.lines ?? []).filter(line => contains(search.trim(), line.documentNo, line.documentTitle, line.warehouseName))}
      rowKey={line => `${line.documentNo}-${line.documentDate}-${line.balance}`}
      emptyText={stockCardId ? 'Hareket yok.' : 'Ekstre için Filtrele / Kolonlar çekmecesinden ürün seçin.'}
    />
  );
}

type InventoryItem = InventoryReport['items'][number];

export function InventoryReportPage() {
  const [report, setReport] = useState<InventoryReport | null>(null);
  const [search, setSearch] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    getInventoryReport().then(setReport).catch(reason => setError(errorText(reason)));
  }, []);

  const columns: ErpListColumn<InventoryItem>[] = [
    { key: 'code', label: 'Stok Kodu', locked: true, render: item => <span className="tasko-code-link">{item.code}</span>, sortValue: item => item.code, filter: { type: 'text', value: item => item.code } },
    { key: 'name', label: 'Ürün', locked: true, render: item => <strong>{item.name}</strong>, sortValue: item => item.name, filter: { type: 'text', value: item => item.name } },
    { key: 'barcode', label: 'Barkod', render: item => item.barcode || '—', sortValue: item => item.barcode ?? '', filter: { type: 'text', value: item => item.barcode ?? '' } },
    { key: 'onHand', label: 'Eldeki Adet', align: 'end', render: item => qty(item.onHand), sortValue: item => item.onHand },
    { key: 'cost', label: 'Birim Maliyet', align: 'end', render: item => money(item.unitCost), sortValue: item => item.unitCost },
    { key: 'value', label: 'Envanter Değeri', align: 'end', render: item => <strong>{money(item.inventoryValue)}</strong>, sortValue: item => item.inventoryValue },
  ];

  return (
    <ErpListView
      storageKey="reportInventory"
      tableId="report-inventory"
      searchId="report-inventory-search"
      icon={<Boxes size={20} strokeWidth={2.1} />}
      title="Stok Envanter ve Maliyet"
      subtitle="Eldeki stok adedi, birim maliyet ve envanter değeri"
      error={error}
      searchValue={search}
      searchPlaceholder="Stok kodu, ürün veya barkod ara..."
      onSearchChange={setSearch}
      headerActions={(
        <ExportButton onClick={() => downloadReport('/api/Reports/inventory.xlsx', 'stok-envanter.xlsx').catch(reason => setError(errorText(reason)))} />
      )}
      toolbar={report && (
        <Summary>
          <SummaryBadge>Toplam envanter değeri {money(report.totalValue)} TL</SummaryBadge>
        </Summary>
      )}
      columns={columns}
      rows={(report?.items ?? []).filter(item => contains(search.trim(), item.code, item.name, item.barcode))}
      rowKey={item => item.code}
      emptyText="Stok yok."
    />
  );
}

const channelOptions: { value: SalesChannelGroup; label: string }[] = [
  { value: 'All', label: 'Tümü' },
  { value: 'Store', label: 'Mağaza' },
  { value: 'Marketplace', label: 'Pazaryeri' },
  { value: 'B2C', label: 'B2C Vitrin' },
];

const isChannelGroup = oneOf<SalesChannelGroup>('All', 'Store', 'Marketplace', 'B2C');

type ProfitItem = ProfitReport['items'][number];

export function SalesProfitPage() {
  const { canAccess } = useAuth();
  const [params] = useSearchParams();
  const [channel, setChannel, resetChannel] = usePreference<SalesChannelGroup>('filters.salesProfit.channel', 'All', isChannelGroup);
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [search, setSearch] = useState('');
  const [report, setReport] = useState<ProfitReport | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    const fromUrl = params.get('channel');
    if (isChannelGroup(fromUrl)) setChannel(fromUrl);
  }, [params]);

  useEffect(() => {
    setError('');
    getSalesProfit(from, to, channel).then(setReport).catch(reason => setError(errorText(reason)));
  }, [from, to, channel]);

  const activeFilters: ErpActiveFilterChip[] = [
    ...(channel !== 'All' ? [{ key: 'channel', label: `Kanal: ${channelOptions.find(option => option.value === channel)?.label ?? channel}`, onRemove: resetChannel }] : []),
    ...dateChips(from, to, () => setFrom(''), () => setTo('')),
  ];

  const columns: ErpListColumn<ProfitItem>[] = [
    { key: 'code', label: 'Stok Kodu', locked: true, render: item => <span className="tasko-code-link">{item.code}</span> },
    { key: 'name', label: 'Ürün', locked: true, render: item => <strong>{item.name}</strong> },
    { key: 'qty', label: 'Satılan Adet', align: 'end', render: item => qty(item.quantitySold) },
    { key: 'sales', label: 'Net Satış', align: 'end', render: item => money(item.netSales) },
    { key: 'cogs', label: 'SMM', align: 'end', render: item => money(item.costOfGoods) },
    { key: 'deduction', label: 'Pazaryeri Kesintisi', align: 'end', render: item => money(item.marketplaceDeduction) },
    {
      key: 'profit',
      label: 'Net Kâr',
      align: 'end',
      render: item => <strong className={item.netProfit < 0 ? 'text-danger' : undefined}>{money(item.netProfit)}</strong>,
    },
  ];

  return (
    <ErpListView
      storageKey="reportSalesProfit"
      tableId="report-profit-table"
      searchId="report-profit-search"
      icon={<TrendingUp size={20} strokeWidth={2.1} />}
      title="Satış ve Kârlılık"
      subtitle="Ürün bazında net satış, satılan malın maliyeti ve net kâr"
      error={error}
      searchValue={search}
      searchPlaceholder="Stok kodu veya ürün ara..."
      onSearchChange={setSearch}
      drawerFilters={(
        <>
          <div>
            <CFormLabel htmlFor="report-channel">Kanal</CFormLabel>
            <CFormSelect id="report-channel" size="sm" value={channel} onChange={event => setChannel(event.target.value as SalesChannelGroup)}>
              {channelOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
            </CFormSelect>
          </div>
          <DateFilters idPrefix="report-profit" from={from} to={to} onFrom={setFrom} onTo={setTo} />
        </>
      )}
      activeFilters={activeFilters}
      onResetFilters={() => { resetChannel(); setFrom(''); setTo(''); }}
      headerActions={(
        <>
          {canAccess(['Administrator', 'B2CManager']) && (
            <Link to={panelPath('/stok/kanal-fiyatlari')} className="btn btn-sm btn-outline-secondary">Kanal Fiyatları</Link>
          )}
          <ExportButton onClick={() => downloadReport(`/api/Reports/sales-profit.xlsx?from=${from}&to=${to}&channel=${channel}`, 'satis-karlilik.xlsx').catch(reason => setError(errorText(reason)))} />
        </>
      )}
      toolbar={report && (
        <Summary>
          <SummaryBadge>Net satış {money(report.netSales)} TL</SummaryBadge>
          <SummaryBadge>SMM {money(report.costOfGoods)} TL</SummaryBadge>
          <SummaryBadge>Net kâr {money(report.netProfit)} TL</SummaryBadge>
        </Summary>
      )}
      columns={columns}
      rows={(report?.items ?? []).filter(item => contains(search.trim(), item.code, item.name))}
      rowKey={item => item.code}
      emptyText="Satış yok."
    />
  );
}

type PartyType = 'customer' | 'supplier';
const isPartyType = oneOf<PartyType>('customer', 'supplier');

type BalanceRow = { id: number; code: string; name: string; debit: number; credit: number; balance: number };
type ExtractView = CustomerExtract;
type ExtractLine = ExtractView['lines'][number];

function yearStart() {
  return `${new Date().getFullYear()}-01-01`;
}

function isoToday() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
}

export function CustomerReportPage() {
  const [params, setParams] = useSearchParams();
  const [partyType, setPartyType, resetPartyType] = usePreference<PartyType>('filters.partyReport.type', 'customer', isPartyType);
  const [customerRows, setCustomerRows] = useState<BalanceRow[]>([]);
  const [supplierRows, setSupplierRows] = useState<BalanceRow[]>([]);
  const [totals, setTotals] = useState<Record<PartyType, { debit: number; credit: number; balance: number } | null>>({ customer: null, supplier: null });
  const [search, setSearch] = useState('');
  const [extractFor, setExtractFor] = useState<BalanceRow | null>(null);
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [extract, setExtract] = useState<ExtractView | null>(null);
  const [error, setError] = useState('');
  const [modalError, setModalError] = useState('');

  useEffect(() => {
    getCustomerBalances()
      .then(report => {
        setCustomerRows(report.items.map(item => ({ id: item.customerId, code: item.code, name: item.name, debit: item.debit, credit: item.credit, balance: item.balance })));
        setTotals(current => ({ ...current, customer: { debit: report.debit, credit: report.credit, balance: report.balance } }));
      })
      .catch(reason => setError(errorText(reason)));
    getSupplierBalances()
      .then(report => {
        setSupplierRows(report.items.map(item => ({ id: item.supplierId, code: item.code, name: item.name, debit: item.debit, credit: item.credit, balance: item.balance })));
        setTotals(current => ({ ...current, supplier: { debit: report.debit, credit: report.credit, balance: report.balance } }));
      })
      .catch(reason => setError(errorText(reason)));
  }, []);

  /** Cari kart kısayolu: ?musteri=12 veya ?tedarikci=7 → bu yılın başından bugüne ekstre açılır. */
  useEffect(() => {
    const customerId = Number(params.get('musteri'));
    const supplierId = Number(params.get('tedarikci'));
    const type: PartyType | null = customerId > 0 ? 'customer' : supplierId > 0 ? 'supplier' : null;
    if (!type) return;
    const id = type === 'customer' ? customerId : supplierId;
    const nextFrom = yearStart();
    const nextTo = isoToday();
    setPartyType(type);
    setFrom(nextFrom);
    setTo(nextTo);
    setExtract(null);
    setModalError('');
    const request = type === 'customer' ? getCustomerExtract(id, nextFrom, nextTo) : getSupplierExtract(id, nextFrom, nextTo);
    request
      .then(view => {
        setExtractFor({ id, code: view.code, name: view.name, debit: 0, credit: 0, balance: view.closingBalance });
        setExtract(view);
      })
      .catch(reason => setError(errorText(reason)));
    setParams({}, { replace: true });
  }, [params, setParams, setPartyType]);

  const loadExtract = (row: BalanceRow, nextFrom = from, nextTo = to) => {
    setModalError('');
    const request = partyType === 'customer'
      ? getCustomerExtract(row.id, nextFrom, nextTo)
      : getSupplierExtract(row.id, nextFrom, nextTo);
    request.then(setExtract).catch(reason => setModalError(errorText(reason)));
  };

  const openExtract = (row: BalanceRow) => {
    setExtract(null);
    setExtractFor(row);
    loadExtract(row);
  };

  const refreshExtract = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (extractFor) loadExtract(extractFor);
  };

  const isCustomer = partyType === 'customer';
  const rows = (isCustomer ? customerRows : supplierRows).filter(row => contains(search.trim(), row.code, row.name));
  const total = totals[partyType];

  const downloadExtract = () => {
    if (!extractFor) return;
    const url = isCustomer
      ? `/api/Reports/customer-extract.xlsx?customerId=${extractFor.id}&from=${from}&to=${to}`
      : `/api/Reports/supplier-extract.xlsx?supplierId=${extractFor.id}&from=${from}&to=${to}`;
    downloadReport(url, isCustomer ? 'cari-ekstre.xlsx' : 'tedarikci-ekstre.xlsx').catch(reason => setModalError(errorText(reason)));
  };

  const columns: ErpListColumn<BalanceRow>[] = [
    { key: 'code', label: 'Cari Kodu', locked: true, render: row => <span className="tasko-code-link">{row.code}</span>, sortValue: row => row.code, filter: { type: 'text', value: row => row.code } },
    { key: 'name', label: 'Ünvan', locked: true, render: row => <strong>{row.name}</strong>, sortValue: row => row.name, filter: { type: 'text', value: row => row.name } },
    { key: 'debit', label: 'Borç', align: 'end', render: row => money(row.debit), sortValue: row => row.debit },
    { key: 'credit', label: 'Alacak', align: 'end', render: row => money(row.credit), sortValue: row => row.credit },
    { key: 'balance', label: 'Bakiye', align: 'end', render: row => <strong>{money(row.balance)}</strong>, sortValue: row => row.balance },
  ];

  const activeFilters: ErpActiveFilterChip[] = isCustomer
    ? []
    : [{ key: 'type', label: 'Cari: Tedarikçi', onRemove: resetPartyType }];

  return (
    <>
      <ErpListView
        storageKey="reportPartyBalances"
        tableId={isCustomer ? 'report-customer-balances' : 'report-supplier-balances'}
        searchId="report-party-search"
        icon={<Users size={20} strokeWidth={2.1} />}
        title="Cari Bakiye ve Ekstre"
        subtitle={isCustomer ? 'Müşteri borç, alacak ve bakiyeleri' : 'Tedarikçi borç, alacak ve bakiyeleri'}
        error={error}
        searchValue={search}
        searchPlaceholder="Cari kodu veya ünvan ara..."
        onSearchChange={setSearch}
        drawerFilters={(
          <div>
            <CFormLabel htmlFor="report-party-type">Cari türü</CFormLabel>
            <CFormSelect id="report-party-type" size="sm" value={partyType} onChange={event => setPartyType(event.target.value as PartyType)}>
              <option value="customer">Müşteri</option>
              <option value="supplier">Tedarikçi</option>
            </CFormSelect>
          </div>
        )}
        activeFilters={activeFilters}
        onResetFilters={resetPartyType}
        headerActions={(
          <ExportButton
            onClick={() => downloadReport(
              isCustomer ? '/api/Reports/customer-balances.xlsx' : '/api/Reports/supplier-balances.xlsx',
              isCustomer ? 'cari-bakiye.xlsx' : 'tedarikci-bakiye.xlsx',
            ).catch(reason => setError(errorText(reason)))}
          />
        )}
        toolbar={total && (
          <Summary>
            <SummaryBadge>Borç {money(total.debit)}</SummaryBadge>
            <SummaryBadge>Alacak {money(total.credit)}</SummaryBadge>
            <SummaryBadge>Bakiye {money(total.balance)}</SummaryBadge>
          </Summary>
        )}
        columns={columns}
        rows={rows}
        rowKey={row => row.id}
        exportFileName={isCustomer ? 'cari-bakiye' : 'tedarikci-bakiye'}
        emptyText="Bakiye yok."
        rowActions={row => [
          { key: 'extract', label: 'Cari Ekstre', icon: <ScrollText size={14} aria-hidden="true" />, onClick: () => openExtract(row) },
        ]}
      />

      <ErpQuickModal
        visible={extractFor !== null}
        size="xl"
        title={`${isCustomer ? 'Müşteri' : 'Tedarikçi'} Ekstresi`}
        subtitle={extractFor ? `${extractFor.code} — ${extractFor.name}` : undefined}
        onClose={() => setExtractFor(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={downloadExtract}>
              <FileSpreadsheet size={14} aria-hidden="true" />
              <span>Ekstre Excel</span>
            </CButton>
            <CButton type="button" size="sm" color="primary" onClick={() => setExtractFor(null)}>Kapat</CButton>
          </>
        )}
      >
        <div className="d-flex flex-column gap-3">
          <form id={isCustomer ? 'report-customer-extract' : 'report-supplier-extract'} className="d-flex flex-wrap align-items-end gap-2 tasko-calm-form" onSubmit={refreshExtract}>
            <div>
              <CFormLabel htmlFor="extract-from">Başlangıç</CFormLabel>
              <CFormInput id="extract-from" size="sm" type="date" value={from} onChange={event => setFrom(event.target.value)} />
            </div>
            <div>
              <CFormLabel htmlFor="extract-to">Bitiş</CFormLabel>
              <CFormInput id="extract-to" size="sm" type="date" value={to} onChange={event => setTo(event.target.value)} />
            </div>
            <CButton type="submit" size="sm" color="light" className="tasko-btn-outline">Getir</CButton>
            {extract && (
              <Summary>
                <SummaryBadge>Açılış {money(extract.openingBalance)}</SummaryBadge>
                <SummaryBadge>Kapanış {money(extract.closingBalance)}</SummaryBadge>
              </Summary>
            )}
          </form>
          {modalError && <div className="alert alert-danger mb-0 py-2 small" role="alert">{modalError}</div>}
          <div className="table-responsive" style={{ maxHeight: 420 }}>
            <CTable small hover className="mb-0" id={isCustomer ? 'report-customer-lines' : 'report-supplier-lines'}>
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Tarih</CTableHeaderCell>
                  <CTableHeaderCell>Fiş</CTableHeaderCell>
                  <CTableHeaderCell>Tür</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Borç</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Alacak</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Bakiye</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {(extract?.lines ?? []).length === 0 && (
                  <CTableRow><CTableDataCell colSpan={6} className="text-body-secondary">Hareket yok.</CTableDataCell></CTableRow>
                )}
                {(extract?.lines ?? []).map((line: ExtractLine) => (
                  <CTableRow key={`${line.documentNo}-${line.transactionDate}-${line.balance}`}>
                    <CTableDataCell>{day(line.transactionDate)}</CTableDataCell>
                    <CTableDataCell>{line.documentNo}</CTableDataCell>
                    <CTableDataCell>{line.entryTitle}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(line.debit)}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(line.credit)}</CTableDataCell>
                    <CTableDataCell className="text-end"><strong>{money(line.balance)}</strong></CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          </div>
        </div>
      </ErpQuickModal>
    </>
  );
}
