import { useEffect, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
import { listCustomers, listParties } from '../finance/api/financeApi';
import { listStockCards } from '../inventory/api/inventoryApi';
import { errorText } from '../../shared/api/httpClient';
import {
  downloadReport,
  getCustomerBalances,
  getCustomerExtract,
  getInventoryReport,
  getSalesProfit,
  getStockExtract,
  getSupplierBalances,
  getSupplierExtract,
  type CustomerBalanceReport,
  type CustomerExtract,
  type InventoryReport,
  type ProfitReport,
  type SalesChannelGroup,
  type StockExtract,
  type SupplierBalanceReport,
  type SupplierExtract,
} from './api/reportsApi';

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 4 });
}

function qty(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { maximumFractionDigits: 4 });
}

function Dates({ from, to, onChange }: { from: string; to: string; onChange: (from: string, to: string) => void }) {
  return (
    <>
      <label>
        Başlangıç
        <input type="date" value={from} onChange={event => onChange(event.target.value, to)} />
      </label>
      <label>
        Bitiş
        <input type="date" value={to} onChange={event => onChange(from, event.target.value)} />
      </label>
    </>
  );
}

export function StockExtractPage() {
  const [cards, setCards] = useState<{ id: number; code: string; name: string }[]>([]);
  const [stockCardId, setStockCardId] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [report, setReport] = useState<StockExtract | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    listStockCards().then(setCards).catch(reason => setError(errorText(reason)));
  }, []);

  const load = (event?: FormEvent) => {
    event?.preventDefault();
    if (!stockCardId) return;
    getStockExtract(Number(stockCardId), from, to).then(setReport).catch(reason => setError(errorText(reason)));
  };

  return (
    <div>
      <h2>Ürün Ekstresi</h2>
      {error && <p role="alert">{error}</p>}
      <form id="report-extract" onSubmit={load}>
        <label>
          Ürün
          <select id="report-product" value={stockCardId} onChange={event => setStockCardId(event.target.value)} required>
            <option value="">Seçin</option>
            {cards.map(card => <option key={card.id} value={card.id}>{card.code} — {card.name}</option>)}
          </select>
        </label>
        <Dates from={from} to={to} onChange={(nextFrom, nextTo) => { setFrom(nextFrom); setTo(nextTo); }} />
        <button type="submit">Getir</button>
        <button type="button" disabled={!stockCardId} onClick={() => downloadReport(`/api/Reports/stock-extract.xlsx?stockCardId=${stockCardId}&from=${from}&to=${to}`, 'urun-ekstresi.xlsx').catch(reason => setError(errorText(reason)))}>Excel İndir</button>
      </form>
      {report && (
        <>
          <p>{report.code} {report.name}. Açılış {qty(report.openingBalance)}, kapanış {qty(report.closingBalance)}.</p>
          <div className="table-scroll">
            <table id="report-extract-table">
              <thead>
                <tr><th>Tarih</th><th>Fiş</th><th>Tür</th><th>Depo</th><th>Giriş</th><th>Çıkış</th><th>Birim maliyet</th><th>Bakiye</th></tr>
              </thead>
              <tbody>
                {report.lines.length === 0 && <tr><td colSpan={8}>Hareket yok.</td></tr>}
                {report.lines.map(line => (
                  <tr key={`${line.documentNo}-${line.documentDate}-${line.balance}`}>
                    <td>{line.documentDate}</td>
                    <td>{line.documentNo}</td>
                    <td>{line.documentTitle}</td>
                    <td>{line.warehouseName}</td>
                    <td>{qty(line.inQuantity)}</td>
                    <td>{qty(line.outQuantity)}</td>
                    <td>{money(line.unitCost)}</td>
                    <td>{qty(line.balance)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  );
}

export function InventoryReportPage() {
  const [report, setReport] = useState<InventoryReport | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    getInventoryReport().then(setReport).catch(reason => setError(errorText(reason)));
  }, []);

  return (
    <div>
      <h2>Stok Envanter ve Maliyet</h2>
      {error && <p role="alert">{error}</p>}
      <button type="button" onClick={() => downloadReport('/api/Reports/inventory.xlsx', 'stok-envanter.xlsx').catch(reason => setError(errorText(reason)))}>Excel İndir</button>
      <div className="table-scroll">
        <table id="report-inventory">
          <thead>
            <tr><th>Stok kodu</th><th>Ürün</th><th>Barkod</th><th>Eldeki adet</th><th>Birim maliyet</th><th>Envanter değeri</th></tr>
          </thead>
          <tbody>
            {(report?.items ?? []).map(item => (
              <tr key={item.code}>
                <td>{item.code}</td>
                <td>{item.name}</td>
                <td>{item.barcode || '—'}</td>
                <td>{qty(item.onHand)}</td>
                <td>{money(item.unitCost)}</td>
                <td>{money(item.inventoryValue)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {report && <p>Toplam envanter değeri {money(report.totalValue)} TL</p>}
    </div>
  );
}

const channelOptions: { value: SalesChannelGroup; label: string }[] = [
  { value: 'All', label: 'Tümü' },
  { value: 'Marketplace', label: 'Pazaryeri' },
  { value: 'B2C', label: 'B2C Vitrin' },
  { value: 'B2B', label: 'B2B' },
];

function parseChannel(value: string | null): SalesChannelGroup {
  if (value === 'Marketplace' || value === 'B2C' || value === 'B2B' || value === 'All') return value;
  return 'All';
}

export function SalesProfitPage() {
  const [params] = useSearchParams();
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [channel, setChannel] = useState<SalesChannelGroup>(() => parseChannel(params.get('channel')));
  const [report, setReport] = useState<ProfitReport | null>(null);
  const [error, setError] = useState('');

  const load = (event?: FormEvent) => {
    event?.preventDefault();
    getSalesProfit(from, to, channel).then(setReport).catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    setChannel(parseChannel(params.get('channel')));
  }, [params]);

  useEffect(() => {
    load();
  }, [channel]);

  return (
    <div>
      <h2>Satış ve Kârlılık</h2>
      {error && <p role="alert">{error}</p>}
      <form id="report-profit" onSubmit={load}>
        <Dates from={from} to={to} onChange={(nextFrom, nextTo) => { setFrom(nextFrom); setTo(nextTo); }} />
        <label>
          Kanal
          <select id="report-channel" value={channel} onChange={event => setChannel(parseChannel(event.target.value))}>
            {channelOptions.map(option => <option key={option.value} value={option.value}>{option.label}</option>)}
          </select>
        </label>
        <button type="submit">Getir</button>
        <button type="button" onClick={() => downloadReport(`/api/Reports/sales-profit.xlsx?from=${from}&to=${to}&channel=${channel}`, 'satis-karlilik.xlsx').catch(reason => setError(errorText(reason)))}>Excel İndir</button>
      </form>
      <div className="table-scroll">
        <table id="report-profit-table">
          <thead>
            <tr><th>Stok kodu</th><th>Ürün</th><th>Satılan adet</th><th>Net satış</th><th>SMM</th><th>Pazaryeri kesintisi</th><th>Net kâr</th></tr>
          </thead>
          <tbody>
            {(report?.items.length ?? 0) === 0 && <tr><td colSpan={7}>Satış yok.</td></tr>}
            {(report?.items ?? []).map(item => (
              <tr key={item.code}>
                <td>{item.code}</td>
                <td>{item.name}</td>
                <td>{qty(item.quantitySold)}</td>
                <td>{money(item.netSales)}</td>
                <td>{money(item.costOfGoods)}</td>
                <td>{money(item.marketplaceDeduction)}</td>
                <td>{money(item.netProfit)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {report && <p>Toplam net kâr {money(report.netProfit)} TL</p>}
    </div>
  );
}

export function CustomerReportPage() {
  const [customers, setCustomers] = useState<{ id: number; code: string; name: string }[]>([]);
  const [suppliers, setSuppliers] = useState<{ id: number; code: string; name: string }[]>([]);
  const [customerId, setCustomerId] = useState('');
  const [supplierId, setSupplierId] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [summary, setSummary] = useState<CustomerBalanceReport | null>(null);
  const [supplierSummary, setSupplierSummary] = useState<SupplierBalanceReport | null>(null);
  const [extract, setExtract] = useState<CustomerExtract | null>(null);
  const [supplierExtract, setSupplierExtract] = useState<SupplierExtract | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    listCustomers().then(setCustomers).catch(reason => setError(errorText(reason)));
    listParties('Suppliers').then(setSuppliers).catch(reason => setError(errorText(reason)));
    getCustomerBalances().then(setSummary).catch(reason => setError(errorText(reason)));
    getSupplierBalances().then(setSupplierSummary).catch(reason => setError(errorText(reason)));
  }, []);

  const loadExtract = (event?: FormEvent) => {
    event?.preventDefault();
    if (!customerId) return;
    getCustomerExtract(Number(customerId), from, to).then(setExtract).catch(reason => setError(errorText(reason)));
  };

  const loadSupplierExtract = (event?: FormEvent) => {
    event?.preventDefault();
    if (!supplierId) return;
    getSupplierExtract(Number(supplierId), from, to).then(setSupplierExtract).catch(reason => setError(errorText(reason)));
  };

  return (
    <div>
      <h2>Cari Bakiye ve Ekstre</h2>
      {error && <p role="alert">{error}</p>}
      <h3>Müşteri</h3>
      <button type="button" onClick={() => downloadReport('/api/Reports/customer-balances.xlsx', 'cari-bakiye.xlsx').catch(reason => setError(errorText(reason)))}>Bakiye Excel</button>
      <div className="table-scroll">
        <table id="report-customer-balances">
          <thead>
            <tr><th>Cari kodu</th><th>Ünvan</th><th>Borç</th><th>Alacak</th><th>Bakiye</th></tr>
          </thead>
          <tbody>
            {(summary?.items ?? []).map(item => (
              <tr key={item.customerId}>
                <td>{item.code}</td>
                <td>{item.name}</td>
                <td>{money(item.debit)}</td>
                <td>{money(item.credit)}</td>
                <td>{money(item.balance)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <form id="report-customer-extract" onSubmit={loadExtract}>
        <label>
          Müşteri
          <select id="report-customer" value={customerId} onChange={event => setCustomerId(event.target.value)} required>
            <option value="">Seçin</option>
            {customers.map(customer => <option key={customer.id} value={customer.id}>{customer.code} — {customer.name}</option>)}
          </select>
        </label>
        <Dates from={from} to={to} onChange={(nextFrom, nextTo) => { setFrom(nextFrom); setTo(nextTo); }} />
        <button type="submit">Ekstre getir</button>
        <button type="button" disabled={!customerId} onClick={() => downloadReport(`/api/Reports/customer-extract.xlsx?customerId=${customerId}&from=${from}&to=${to}`, 'cari-ekstre.xlsx').catch(reason => setError(errorText(reason)))}>Ekstre Excel</button>
      </form>
      {extract && (
        <>
          <p>{extract.code} {extract.name}. Açılış {money(extract.openingBalance)}, kapanış {money(extract.closingBalance)}.</p>
          <div className="table-scroll">
            <table id="report-customer-lines">
              <thead>
                <tr><th>Tarih</th><th>Fiş</th><th>Tür</th><th>Borç</th><th>Alacak</th><th>Bakiye</th></tr>
              </thead>
              <tbody>
                {extract.lines.length === 0 && <tr><td colSpan={6}>Hareket yok.</td></tr>}
                {extract.lines.map(line => (
                  <tr key={`${line.documentNo}-${line.transactionDate}-${line.balance}`}>
                    <td>{line.transactionDate}</td>
                    <td>{line.documentNo}</td>
                    <td>{line.entryTitle}</td>
                    <td>{money(line.debit)}</td>
                    <td>{money(line.credit)}</td>
                    <td>{money(line.balance)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}

      <h3>Tedarikçi</h3>
      <button type="button" onClick={() => downloadReport('/api/Reports/supplier-balances.xlsx', 'tedarikci-bakiye.xlsx').catch(reason => setError(errorText(reason)))}>Tedarikçi bakiye Excel</button>
      <div className="table-scroll">
        <table id="report-supplier-balances">
          <thead>
            <tr><th>Cari kodu</th><th>Ünvan</th><th>Borç</th><th>Alacak</th><th>Bakiye</th></tr>
          </thead>
          <tbody>
            {(supplierSummary?.items ?? []).map(item => (
              <tr key={item.supplierId}>
                <td>{item.code}</td>
                <td>{item.name}</td>
                <td>{money(item.debit)}</td>
                <td>{money(item.credit)}</td>
                <td>{money(item.balance)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <form id="report-supplier-extract" onSubmit={loadSupplierExtract}>
        <label>
          Tedarikçi
          <select id="report-supplier" value={supplierId} onChange={event => setSupplierId(event.target.value)} required>
            <option value="">Seçin</option>
            {suppliers.map(supplier => <option key={supplier.id} value={supplier.id}>{supplier.code} — {supplier.name}</option>)}
          </select>
        </label>
        <Dates from={from} to={to} onChange={(nextFrom, nextTo) => { setFrom(nextFrom); setTo(nextTo); }} />
        <button type="submit">Ekstre getir</button>
        <button type="button" disabled={!supplierId} onClick={() => downloadReport(`/api/Reports/supplier-extract.xlsx?supplierId=${supplierId}&from=${from}&to=${to}`, 'tedarikci-ekstre.xlsx').catch(reason => setError(errorText(reason)))}>Ekstre Excel</button>
      </form>
      {supplierExtract && (
        <>
          <p>{supplierExtract.code} {supplierExtract.name}. Açılış {money(supplierExtract.openingBalance)}, kapanış {money(supplierExtract.closingBalance)}.</p>
          <div className="table-scroll">
            <table id="report-supplier-lines">
              <thead>
                <tr><th>Tarih</th><th>Fiş</th><th>Tür</th><th>Borç</th><th>Alacak</th><th>Bakiye</th></tr>
              </thead>
              <tbody>
                {supplierExtract.lines.length === 0 && <tr><td colSpan={6}>Hareket yok.</td></tr>}
                {supplierExtract.lines.map(line => (
                  <tr key={`${line.documentNo}-${line.transactionDate}-${line.balance}`}>
                    <td>{line.transactionDate}</td>
                    <td>{line.documentNo}</td>
                    <td>{line.entryTitle}</td>
                    <td>{money(line.debit)}</td>
                    <td>{money(line.credit)}</td>
                    <td>{money(line.balance)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  );
}
