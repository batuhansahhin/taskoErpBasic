import { type FormEvent, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { errorText } from '../../shared/api/httpClient';
import {
  type LookupItem,
  type SalesChannel,
  type StockDocumentType,
  type StockLedgerPage as LedgerPage,
  getStockEntryLookups,
  getStockLedger,
} from './api/inventoryApi';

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

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 4 });
}

function directionLabel(direction: number) {
  if (direction > 0) return 'Giriş';
  if (direction < 0) return 'Çıkış';
  return 'Kayıt';
}

export function StockLedgerPage() {
  const [warehouses, setWarehouses] = useState<LookupItem[]>([]);
  const [searchParams] = useSearchParams();
  const [filters, setFilters] = useState({ from: '', to: '', documentType: '', channel: '', warehouseId: searchParams.get('depo') ?? '', search: '' });
  const [page, setPage] = useState<LedgerPage>({ items: [], page: 1, pageSize: 50, totalCount: 0 });
  const [error, setError] = useState('');

  const load = async (nextPage = 1) => {
    const params = new URLSearchParams({ page: String(nextPage), pageSize: '50' });
    Object.entries(filters).forEach(([key, value]) => {
      if (value) params.set(key, value);
    });
    const result = await getStockLedger(params.toString());
    setPage(result);
  };

  useEffect(() => {
    getStockEntryLookups()
      .then(lookups => setWarehouses(lookups.warehouses))
      .catch(reason => setError(errorText(reason)));
    load().catch(reason => setError(errorText(reason)));
  }, []);

  const search = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    load(1).catch(reason => setError(errorText(reason)));
  };

  const pages = Math.max(1, Math.ceil(page.totalCount / page.pageSize));

  return (
    <div>
      <h2>Stok Hareketleri</h2>
      {error && <p role="alert">{error}</p>}
      <form id="ledger-filters" onSubmit={search}>
        <label>
          Başlangıç
          <input id="ledger-from" type="date" value={filters.from} onChange={event => setFilters({ ...filters, from: event.target.value })} />
        </label>
        <label>
          Bitiş
          <input id="ledger-to" type="date" value={filters.to} onChange={event => setFilters({ ...filters, to: event.target.value })} />
        </label>
        <label>
          Belge
          <select id="ledger-type" value={filters.documentType} onChange={event => setFilters({ ...filters, documentType: event.target.value })}>
            <option value="">Tümü</option>
            {Object.entries(typeLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
        <label>
          Kanal
          <select id="ledger-channel" value={filters.channel} onChange={event => setFilters({ ...filters, channel: event.target.value })}>
            <option value="">Tümü</option>
            <option value="Store">Mağaza</option>
            <option value="Trendyol">Trendyol</option>
            <option value="Hepsiburada">Hepsiburada</option>
            <option value="Ciceksepeti">Çiçeksepeti</option>
          </select>
        </label>
        <label>
          Depo
          <select id="ledger-warehouse" value={filters.warehouseId} onChange={event => setFilters({ ...filters, warehouseId: event.target.value })}>
            <option value="">Tümü</option>
            {warehouses.map(warehouse => <option key={warehouse.id} value={warehouse.id}>{warehouse.title}</option>)}
          </select>
        </label>
        <label>
          Ürün
          <input id="ledger-search" value={filters.search} onChange={event => setFilters({ ...filters, search: event.target.value })} placeholder="Ad, kod veya barkod" />
        </label>
        <button type="submit">Getir</button>
      </form>
      <div className="table-scroll">
        <table id="ledger-results">
          <thead>
            <tr>
              <th>Tarih</th>
              <th>Belge</th>
              <th>Tür</th>
              <th>Kanal</th>
              <th>Depo</th>
              <th>Ürün</th>
              <th>Yön</th>
              <th>Miktar</th>
              <th>Birim maliyet</th>
              <th>Satış fiyatı</th>
              <th>Kesinti</th>
              <th>Net kâr</th>
            </tr>
          </thead>
          <tbody>
            {page.items.length === 0 && <tr><td colSpan={12}>Hareket yok.</td></tr>}
            {page.items.map(row => (
              <tr key={row.lineId}>
                <td>{row.documentDate}</td>
                <td>{row.documentNo}</td>
                <td>{typeLabels[row.documentType] ?? row.documentType}</td>
                <td>{row.channel ? channelLabels[row.channel] ?? row.channel : '—'}</td>
                <td>{row.warehouseName}</td>
                <td>{row.code} {row.name}</td>
                <td>{directionLabel(row.direction)}</td>
                <td>{money(row.signedQuantity)}</td>
                <td>{money(row.unitCost)}</td>
                <td>{money(row.unitPrice)}</td>
                <td>{money(row.channelDeduction)}</td>
                <td>{money(row.netProfit)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p>
        {page.totalCount} hareket
        {pages > 1 && (
          <>
            <button type="button" disabled={page.page <= 1} onClick={() => load(page.page - 1).catch(reason => setError(reason.message))}>Önceki</button>
            <button type="button" disabled={page.page >= pages} onClick={() => load(page.page + 1).catch(reason => setError(reason.message))}>Sonraki</button>
          </>
        )}
      </p>
    </div>
  );
}
