import { useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import {
  type MarketplaceMapping,
  type MockMarketplaceState,
  type MockOrder,
  cancelMockOrder,
  getMockState,
  listMappings,
  simulateMockOrder,
} from './api/marketplaceApi';

type MockChannel = 'Trendyol' | 'Hepsiburada' | 'Ciceksepeti';

type MockCustomer = {
  customerName: string;
  city: string;
  district: string;
};

function isMockChannel(value: string): value is MockChannel {
  return value === 'Trendyol' || value === 'Hepsiburada' || value === 'Ciceksepeti';
}

const channels: [MockChannel, string][] = [
  ['Trendyol', 'Trendyol'],
  ['Hepsiburada', 'Hepsiburada'],
  ['Ciceksepeti', 'Çiçeksepeti'],
];

const defaults: Record<MockChannel, MockCustomer> = {
  Trendyol: { customerName: 'Ayşe Yılmaz', city: 'Kocaeli', district: 'İzmit' },
  Hepsiburada: { customerName: 'Mehmet Kaya', city: 'İstanbul', district: 'Kadıköy' },
  Ciceksepeti: { customerName: 'Zeynep Demir', city: 'Ankara', district: 'Çankaya' },
};

export function MarketplaceMockConsole() {
  const [channel, setChannel] = useState<MockChannel>('Trendyol');
  const [mappings, setMappings] = useState<MarketplaceMapping[]>([]);
  const [productId, setProductId] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [customer, setCustomer] = useState<MockCustomer>(defaults.Trendyol);
  const [state, setState] = useState<MockMarketplaceState>({ orders: [], stock: [] });
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const load = () => {
    Promise.all([listMappings(), getMockState()])
      .then(([rows, snapshot]) => {
        setMappings(rows ?? []);
        setState(snapshot ?? { orders: [], stock: [] });
        setError('');
      })
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    load();
    const timer = setInterval(load, 5000);
    return () => clearInterval(timer);
  }, []);

  const products = mappings.filter(item => item.channel === channel);
  const selected = products.find(item => String(item.id) === productId) ?? products[0];

  const changeChannel = (value: string) => {
    if (!isMockChannel(value)) return;
    setChannel(value);
    setCustomer(defaults[value]);
    setProductId('');
  };

  const send = async () => {
    if (!selected) return;
    setBusy(true);
    setError('');
    setMessage('');
    try {
      const created = await simulateMockOrder({
          channel,
          externalBarcode: selected.externalBarcode,
          quantity: Number(quantity),
          customerName: customer.customerName,
          city: customer.city,
          district: customer.district,
          price: 170.9,
      });
      setMessage(`${created.orderNumber} mock havuza bırakıldı. Sandbox açıkken Şimdi Eşitle ile çekilir.`);
      load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setBusy(false);
    }
  };

  const cancel = async (order: MockOrder) => {
    setError('');
    try {
      await cancelMockOrder(order.channel, order.orderNumber);
      setMessage(`${order.orderNumber} iptal edildi. Sonraki eşitlemede stok geri alınır.`);
      load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <section className="mock-console" id="mock-console">
      <h2>Deneme Siparişi</h2>
      <p className="credential-meta">Sandbox işaretli ayarlar geliştirme ortamında bu sunucuya gider. Canlı anahtar burada kullanılmaz.</p>
      {error && <p role="alert">{error}</p>}
      {message && <p id="mock-message">{message}</p>}
      <div className="credential-actions">
        <label>
          Kanal
          <select id="mock-channel" value={channel} onChange={event => changeChannel(event.target.value)}>
            {channels.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
        <label>
          Eşleşmiş ürün
          <select id="mock-product" value={selected ? String(selected.id) : ''} onChange={event => setProductId(event.target.value)}>
            {products.length === 0 && <option value="">Eşleme yok</option>}
            {products.map(item => (
              <option key={item.id} value={item.id}>{item.code} · {item.name} · {item.externalBarcode}</option>
            ))}
          </select>
        </label>
        <label>
          Adet
          <input id="mock-qty" type="number" min="0.0001" step="any" value={quantity} onChange={event => setQuantity(event.target.value)} />
        </label>
        <label>
          Müşteri
          <input id="mock-customer" value={customer.customerName} onChange={event => setCustomer({ ...customer, customerName: event.target.value })} />
        </label>
        <label>
          İl
          <input id="mock-city" value={customer.city} onChange={event => setCustomer({ ...customer, city: event.target.value })} />
        </label>
        <label>
          İlçe
          <input id="mock-district" value={customer.district} onChange={event => setCustomer({ ...customer, district: event.target.value })} />
        </label>
        <button id="mock-send" type="button" disabled={busy || !selected} onClick={send}>Sahte Sipariş Gönder</button>
      </div>
      <h3>Pazaryerine ulaşan son stok</h3>
      <div className="table-scroll">
        <table id="mock-stock">
          <thead>
            <tr><th>Kanal</th><th>Barkod</th><th>Adet</th><th>Zaman</th></tr>
          </thead>
          <tbody>
            {(state.stock ?? []).length === 0 && <tr><td colSpan={4}>Henüz stok bildirimi yok.</td></tr>}
            {(state.stock ?? []).map(row => (
              <tr key={`${row.channel}-${row.barcode}`}>
                <td>{row.channel}</td>
                <td>{row.barcode}</td>
                <td>{row.quantity}</td>
                <td>{new Date(row.receivedAt).toLocaleString('tr-TR')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <h3>Mock siparişler</h3>
      <div className="table-scroll">
        <table id="mock-orders">
          <thead>
            <tr><th>Kanal</th><th>Sipariş</th><th>Müşteri</th><th>Barkod</th><th>Adet</th><th>Durum</th><th></th></tr>
          </thead>
          <tbody>
            {(state.orders ?? []).length === 0 && <tr><td colSpan={7}>Mock sipariş yok.</td></tr>}
            {(state.orders ?? []).map(order => (
              <tr key={`${order.channel}-${order.orderNumber}`}>
                <td>{order.channel}</td>
                <td>{order.orderNumber}</td>
                <td>{order.customerName}</td>
                <td>{order.barcode}</td>
                <td>{order.quantity}</td>
                <td>{order.status}</td>
                <td>
                  {order.status !== 'Cancelled' && (
                    <button type="button" className="secondary" onClick={() => cancel(order)}>İptal Et</button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}
