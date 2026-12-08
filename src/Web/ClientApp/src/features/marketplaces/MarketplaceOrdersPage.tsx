import { type FormEvent, useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import type { MarketplaceOrderStatus, SalesChannel } from '../../shared/api/enums';
import {
  type MarketplaceOrderListItem,
  createMarketplaceOrder,
  downloadOrderExcel,
  listMarketplaceOrders,
  setMarketplaceOrderStatus,
} from './api/marketplaceApi';
import { ExcelImportModal } from './pages/ExcelImportModal';
import { ManualOrderModal } from './pages/ManualOrderModal';

const statuses: [string, string][] = [
  ['', 'Tümü'],
  ['New', 'Yeni'],
  ['Packed', 'Paketlendi'],
  ['Shipped', 'Kargolandı'],
];

const channelLabels: Partial<Record<SalesChannel, string>> = {
  Trendyol: 'Trendyol',
  Hepsiburada: 'Hepsiburada',
  Ciceksepeti: 'Çiçeksepeti',
  B2C: 'B2C',
};

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

const emptySimulate = {
  channel: 'Trendyol',
  externalBarcode: '',
  quantity: '1',
  customerName: '',
  city: '',
  district: '',
  cargoTrackingCode: '',
};

export function MarketplaceOrdersPage() {
  const [status, setStatus] = useState('New');
  const [orders, setOrders] = useState<MarketplaceOrderListItem[]>([]);
  const [selected, setSelected] = useState<number[]>([]);
  const [preview, setPreview] = useState(false);
  const [simulateOpen, setSimulateOpen] = useState(false);
  const [manualOpen, setManualOpen] = useState(false);
  const [excelOpen, setExcelOpen] = useState(false);
  const [draft, setDraft] = useState(emptySimulate);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = (nextStatus = status) => {
    const params = new URLSearchParams();
    if (nextStatus) params.set('status', nextStatus);
    listMarketplaceOrders(params.toString())
      .then(rows => {
        setOrders(rows ?? []);
        setSelected([]);
      })
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    load(status);
  }, [status]);

  const toggle = (id: number) => {
    setSelected(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id]);
  };

  const simulate = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const created = await createMarketplaceOrder({
          channel: draft.channel,
          externalBarcode: undefined,
          customerName: draft.customerName,
          city: draft.city,
          district: draft.district,
          cargoTrackingCode: draft.cargoTrackingCode,
          lines: [{ externalBarcode: draft.externalBarcode, quantity: Number(draft.quantity) }],
      });
      setMessage(`${created.orderNumber} havuza alındı. Belge ${created.documentNo}.`);
      setSimulateOpen(false);
      setDraft(emptySimulate);
      setStatus('New');
      load('New');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const mark = async (order: MarketplaceOrderListItem, next: MarketplaceOrderStatus) => {
    setError('');
    try {
      await setMarketplaceOrderStatus(order.id, { status: next, cargoTrackingCode: order.cargoTrackingCode });
      load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const previewRows = orders.filter(order => selected.includes(order.id));

  return (
    <div>
      <header style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '0.75rem' }}>
        <h2>Gelen Siparişler</h2>
        <div className="credential-actions">
          <button id="manual-order-open" type="button" onClick={() => setManualOpen(true)}>+ Manuel Sipariş</button>
          <button id="excel-import-open" type="button" className="secondary" onClick={() => setExcelOpen(true)}>Excel İle Yükle</button>
          <button id="excel-export" type="button" className="secondary" onClick={() => downloadOrderExcel(`/api/orders/export-excel${status ? `?status=${status}` : ''}`, 'siparisler.xlsx').catch(reason => setError(errorText(reason)))}>Excel İndir</button>
        </div>
      </header>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}
      <div className="channel-toolbar">
        <label>
          Durum
          <select id="order-status" value={status} onChange={event => setStatus(event.target.value)}>
            {statuses.map(([value, label]) => <option key={value || 'all'} value={value}>{label}</option>)}
          </select>
        </label>
        <button id="order-simulate" type="button" onClick={() => setSimulateOpen(true)}>Test Siparişi Simüle Et</button>
        <button id="order-preview" type="button" className="secondary" disabled={selected.length === 0} onClick={() => setPreview(true)}>Kargo barkodu önizleme</button>
      </div>
      <div className="table-scroll">
        <table id="order-list">
          <thead>
            <tr>
              <th></th>
              <th>Sipariş</th>
              <th>Kanal</th>
              <th>Müşteri</th>
              <th>İl / İlçe</th>
              <th>Kargo</th>
              <th>Tutar</th>
              <th>Belge</th>
              <th>Durum</th>
            </tr>
          </thead>
          <tbody>
            {orders.length === 0 && <tr><td colSpan={9}>Sipariş yok.</td></tr>}
            {orders.map(order => (
              <tr key={order.id}>
                <td><input type="checkbox" aria-label={`${order.orderNumber} seç`} checked={selected.includes(order.id)} onChange={() => toggle(order.id)} /></td>
                <td>{order.orderNumber}</td>
                <td>{channelLabels[order.channel] ?? order.channel}</td>
                <td>{order.customerName}</td>
                <td>{[order.city, order.district].filter(Boolean).join(' / ') || '—'}</td>
                <td>{order.cargoTrackingCode || '—'}</td>
                <td>{money(order.total)} TL</td>
                <td>{order.documentNo}</td>
                <td>
                  {order.status === 'New' && <button type="button" onClick={() => mark(order, 'Packed')}>Paketlendi</button>}
                  {order.status === 'Packed' && <button type="button" onClick={() => mark(order, 'Shipped')}>Kargolandı</button>}
                  {order.status !== 'New' && order.status !== 'Packed' && order.status}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {preview && (
        <>
          <button type="button" className="drawer-backdrop modal-backdrop" aria-label="Kapat" onClick={() => setPreview(false)} />
          <div className="product-picker" role="dialog" aria-labelledby="cargo-preview-title">
            <header className="drawer-head">
              <h2 id="cargo-preview-title">Kargo barkodu önizleme</h2>
              <button type="button" className="secondary" onClick={() => setPreview(false)}>Kapat</button>
            </header>
            <div id="cargo-preview">
              {previewRows.map(order => (
                <article key={order.id} className="profit-card">
                  <strong>{order.cargoTrackingCode || order.orderNumber}</strong>
                  <span>{order.customerName}</span>
                  <small>{[order.city, order.district].filter(Boolean).join(' / ') || 'Adres yok'}</small>
                  <small>{channelLabels[order.channel] ?? order.channel} · {order.orderNumber}</small>
                </article>
              ))}
            </div>
            <button id="order-print" type="button" onClick={() => window.print()}>Yazdır</button>
          </div>
        </>
      )}
      {manualOpen && <ManualOrderModal onClose={() => setManualOpen(false)} onCreated={() => { setMessage('Manuel sipariş taslak olarak havuza alındı.'); setStatus('New'); load('New'); }} />}
      {excelOpen && <ExcelImportModal onClose={() => setExcelOpen(false)} onImported={count => { setMessage(`${count} sipariş taslak olarak havuza alındı.`); setStatus('New'); load('New'); }} />}
      {simulateOpen && (
        <>
          <button type="button" className="drawer-backdrop modal-backdrop" aria-label="Kapat" onClick={() => setSimulateOpen(false)} />
          <div className="product-picker" role="dialog" aria-labelledby="simulate-title">
            <header className="drawer-head">
              <h2 id="simulate-title">Test siparişi</h2>
              <button type="button" className="secondary" onClick={() => setSimulateOpen(false)}>Kapat</button>
            </header>
            <form id="simulate-form" onSubmit={simulate}>
              <label>
                Kanal
                <select id="simulate-channel" value={draft.channel} onChange={event => setDraft({ ...draft, channel: event.target.value })}>
                  <option value="Trendyol">Trendyol</option>
                  <option value="Hepsiburada">Hepsiburada</option>
                  <option value="Ciceksepeti">Çiçeksepeti</option>
                </select>
              </label>
              <label>
                Pazaryeri barkodu
                <input id="simulate-barcode" value={draft.externalBarcode} onChange={event => setDraft({ ...draft, externalBarcode: event.target.value })} required />
              </label>
              <label>
                Adet
                <input id="simulate-qty" type="number" min="0.0001" step="any" value={draft.quantity} onChange={event => setDraft({ ...draft, quantity: event.target.value })} required />
              </label>
              <label>
                Müşteri
                <input id="simulate-customer" value={draft.customerName} onChange={event => setDraft({ ...draft, customerName: event.target.value })} required />
              </label>
              <label>
                İl
                <input id="simulate-city" value={draft.city} onChange={event => setDraft({ ...draft, city: event.target.value })} />
              </label>
              <label>
                İlçe
                <input id="simulate-district" value={draft.district} onChange={event => setDraft({ ...draft, district: event.target.value })} />
              </label>
              <label>
                Kargo kodu
                <input id="simulate-cargo" value={draft.cargoTrackingCode} onChange={event => setDraft({ ...draft, cargoTrackingCode: event.target.value })} />
              </label>
              <button id="simulate-save" type="submit" disabled={saving}>Havuza al</button>
            </form>
          </div>
        </>
      )}
    </div>
  );
}
