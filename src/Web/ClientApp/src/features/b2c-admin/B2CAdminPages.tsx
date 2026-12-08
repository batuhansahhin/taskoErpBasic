import { MessageCircle } from 'lucide-react';
import { useEffect, useState, type FormEvent } from 'react';
import { errorText } from '../../shared/api/httpClient';
import { setMarketplaceOrderStatus } from '../marketplaces/api/marketplaceApi';
import {
  confirmB2CTransfer,
  createB2CCoupon,
  listB2CCoupons,
  listB2COrders,
  resolveB2CReturnRequest,
  setB2CCouponActive,
  type B2CCoupon,
  type B2COrder,
} from './api/b2cAdminApi';

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function whatsAppLink(order: B2COrder, cargoCode: string, statusOverride?: string) {
  const digits = (order.phone || '').replace(/\D/g, '').replace(/^0+/, '');
  if (!digits) return null;
  const phone = digits.startsWith('90') ? digits : `90${digits}`;
  const status = statusOverride ?? statusLabels[order.status] ?? order.status;
  const cargo = cargoCode
    ? ` Kargo takip numaranız: ${cargoCode}. Paketinizi bu kod ile takip edebilirsiniz.`
    : ' Kargo takip bilgisi henüz oluşmadı.';
  const text = `Merhaba ${order.customerName}, ${order.orderNumber} numaralı siparişinizin durumu: ${status}.${cargo}`;
  return `https://wa.me/${phone}?text=${encodeURIComponent(text)}`;
}

function openWhatsAppTracking(order: B2COrder, cargoCode: string) {
  const href = whatsAppLink(order, cargoCode, 'Kargolandı');
  if (!href || !cargoCode.trim()) return false;
  window.open(href, '_blank', 'noopener,noreferrer');
  return true;
}

function paymentStatusLabel(value?: string | number | null) {
  if (value === 'Paid' || value === 2) return 'Ödendi';
  if (value === 'Pending' || value === 1) return 'Bekliyor';
  if (value === 'Failed' || value === 3) return 'Başarısız';
  return '—';
}

function transferReady(order: B2COrder) {
  if (order.paymentMethod === 'Havale-EFT') return order.transferReceived;
  if (order.paymentMethod === 'Kredi Kartı') {
    return order.paymentStatus === 'Paid' || order.paymentStatus === 2;
  }
  return true;
}

const statusLabels: Record<string, string> = {
  New: 'Yeni',
  Packed: 'Paketlendi',
  Shipped: 'Kargolandı',
  Cancelled: 'İptal',
};

export function B2COrdersPage() {
  const [orders, setOrders] = useState<B2COrder[]>([]);
  const [cargo, setCargo] = useState<Record<number, string>>({});
  const [error, setError] = useState('');

  const load = () => listB2COrders().then(setOrders).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const ship = async (order: B2COrder, status: 'Packed' | 'Shipped', notify = false) => {
    setError('');
    const cargoCode = (cargo[order.id] || order.cargoTrackingCode || '').trim();
    try {
      await setMarketplaceOrderStatus(order.id, { status, cargoTrackingCode: cargoCode });
      await load();
      if (notify && status === 'Shipped' && cargoCode && transferReady(order)) {
        openWhatsAppTracking(order, cargoCode);
      }
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const confirm = async (id: number) => {
    setError('');
    try {
      await confirmB2CTransfer(id);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const notifyTracking = (order: B2COrder) => {
    const cargoCode = (cargo[order.id] || order.cargoTrackingCode || '').trim();
    if (!transferReady(order)) {
      setError('Önce havaleyi onaylayın.');
      return;
    }
    if (!cargoCode) {
      setError('WhatsApp için kargo takip kodu girin.');
      return;
    }
    setError('');
    openWhatsAppTracking(order, cargoCode);
  };

  return (
    <div>
      <h2>B2C Siparişleri ve Havale Onayı</h2>
      {error && <p role="alert">{error}</p>}
      <div className="table-scroll">
        <table id="b2c-orders">
          <thead>
            <tr>
              <th>Sipariş</th>
              <th>Fiş</th>
              <th>Müşteri</th>
              <th>Fatura</th>
              <th>Ödeme</th>
              <th>Hediye</th>
              <th>İade</th>
              <th>Durum</th>
              <th>Tutar</th>
              <th>Kargo kodu</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {orders.length === 0 && <tr><td colSpan={11}>B2C siparişi yok.</td></tr>}
            {orders.map(order => {
              const cargoCode = cargo[order.id] ?? order.cargoTrackingCode ?? '';
              const canNotify = Boolean(transferReady(order) && cargoCode.trim() && whatsAppLink(order, cargoCode));
              const invoice = order.invoiceType === 'Kurumsal'
                ? [order.companyTitle, order.taxId && `VKN ${order.taxId}`].filter(Boolean).join(' · ')
                : (order.invoiceType || 'Bireysel');
              return (
                <tr key={order.id} className={order.returnRequested ? 'is-return-request' : undefined}>
                  <td>{order.orderNumber}</td>
                  <td>{order.documentNo}</td>
                  <td>{order.customerName}</td>
                  <td title={invoice}>{invoice || '—'}</td>
                  <td>
                    {order.paymentMethod === 'Havale-EFT'
                      ? (order.transferReceived ? 'Havale onaylandı' : 'Havale bekliyor')
                      : order.paymentMethod === 'Kredi Kartı'
                        ? `Kart · ${paymentStatusLabel(order.paymentStatus)}`
                        : (order.paymentMethod || '—')}
                  </td>
                  <td>
                    {(order.wantGiftPackage || order.giftNote) ? (
                      <span className="badge packing-gift-badge" title={order.giftNote || undefined}>
                        {order.wantGiftPackage ? 'Hediye paketi' : 'Not'}
                        {order.giftNote ? ` — ${order.giftNote}` : ''}
                      </span>
                    ) : '—'}
                  </td>
                  <td>
                    {order.returnRequested ? (
                      <span className="badge" title={order.returnRequestNote || undefined}>
                        İade talebi{order.returnRequestNote ? ` — ${order.returnRequestNote}` : ''}
                      </span>
                    ) : '—'}
                  </td>
                  <td>{statusLabels[order.status] ?? order.status}</td>
                  <td>{money(order.total)}</td>
                  <td>
                    <input
                      aria-label={`${order.orderNumber} kargo`}
                      value={cargoCode}
                      onChange={event => setCargo(current => ({ ...current, [order.id]: event.target.value }))}
                    />
                  </td>
                  <td>
                    {canNotify && (
                      <button
                        type="button"
                        className="contrast"
                        onClick={() => notifyTracking(order)}
                        aria-label={`${order.orderNumber} WhatsApp takip gönder`}
                        title="WhatsApp takip gönder"
                      >
                        <MessageCircle size={16} aria-hidden="true" /> WhatsApp
                      </button>
                    )}
                    {order.returnRequested && (
                      <button
                        type="button"
                        className="secondary"
                        onClick={async () => {
                          setError('');
                          try {
                            await resolveB2CReturnRequest(order.id);
                            await load();
                          } catch (reason) {
                            setError(errorText(reason));
                          }
                        }}
                      >
                        İadeyi kapat
                      </button>
                    )}
                    {order.paymentMethod === 'Havale-EFT' && !order.transferReceived && (
                      <button type="button" onClick={() => confirm(order.id)}>Havaleyi onayla</button>
                    )}
                    {order.status === 'New' && <button type="button" onClick={() => ship(order, 'Packed')}>Paketlendi</button>}
                    {order.status !== 'Shipped' && order.status !== 'Cancelled' && (
                      <button type="button" onClick={() => ship(order, 'Shipped', true)}>Kargolandı</button>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
}

type CouponForm = {
  code: string;
  discountType: 'Percentage' | 'FixedAmount';
  discountValue: number;
  minCartTotal: number;
  usageLimit: number;
  expiresAt: string;
  isActive: boolean;
};

const emptyCoupon: CouponForm = {
  code: '',
  discountType: 'Percentage',
  discountValue: 10,
  minCartTotal: 0,
  usageLimit: 0,
  expiresAt: '',
  isActive: true,
};

export function B2CCouponsPage() {
  const [rows, setRows] = useState<B2CCoupon[]>([]);
  const [form, setForm] = useState(emptyCoupon);
  const [error, setError] = useState('');

  const load = () => listB2CCoupons().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const create = async (event: FormEvent) => {
    event.preventDefault();
    setError('');
    try {
      await createB2CCoupon({
        code: form.code,
        discountType: form.discountType,
        discountValue: Number(form.discountValue || 0),
        minCartTotal: Number(form.minCartTotal || 0),
        usageLimit: Number(form.usageLimit || 0),
        expiresAt: form.expiresAt ? new Date(form.expiresAt).toISOString() : null,
        isActive: form.isActive,
      });
      setForm(emptyCoupon);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const toggle = async (row: B2CCoupon) => {
    setError('');
    try {
      await setB2CCouponActive(row.id, !row.isActive);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <div>
      <h2>Kupon ve Kampanyalar</h2>
      {error && <p role="alert">{error}</p>}
      <form id="b2c-coupon" onSubmit={create}>
        <label>
          Kupon kodu
          <input id="coupon-code" required maxLength={40} value={form.code} onChange={event => setForm(current => ({ ...current, code: event.target.value }))} />
        </label>
        <label>
          İndirim tipi
          <select value={form.discountType} onChange={event => setForm(current => ({ ...current, discountType: event.target.value as 'Percentage' | 'FixedAmount' }))}>
            <option value="Percentage">Yüzde</option>
            <option value="FixedAmount">Sabit tutar</option>
          </select>
        </label>
        <label>
          İndirim değeri
          <input type="number" min="0.01" step="0.01" value={form.discountValue} onChange={event => setForm(current => ({ ...current, discountValue: Number(event.target.value || 0) }))} />
        </label>
        <label>
          Minimum sepet tutarı
          <input type="number" min="0" step="0.01" value={form.minCartTotal} onChange={event => setForm(current => ({ ...current, minCartTotal: Number(event.target.value || 0) }))} />
        </label>
        <label>
          Kullanım limiti (0 = sınırsız)
          <input type="number" min="0" step="1" value={form.usageLimit} onChange={event => setForm(current => ({ ...current, usageLimit: Number(event.target.value || 0) }))} />
        </label>
        <label>
          Son kullanma
          <input type="datetime-local" value={form.expiresAt} onChange={event => setForm(current => ({ ...current, expiresAt: event.target.value }))} />
        </label>
        <button type="submit">Kupon oluştur</button>
      </form>
      <div className="table-scroll">
        <table id="b2c-coupons">
          <thead>
            <tr>
              <th>Kod</th>
              <th>İndirim</th>
              <th>Minimum sepet</th>
              <th>Kullanım</th>
              <th>Son kullanma</th>
              <th>Durum</th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && <tr><td colSpan={6}>Kupon yok.</td></tr>}
            {rows.map(row => (
              <tr key={row.id}>
                <td>{row.code}</td>
                <td>{row.discountType === 'Percentage' ? `%${row.discountValue}` : money(row.discountValue)}</td>
                <td>{money(row.minCartTotal)}</td>
                <td>{row.usedCount}{row.usageLimit > 0 ? ` / ${row.usageLimit}` : ''}</td>
                <td>{row.expiresAt ? new Date(row.expiresAt).toLocaleString('tr-TR') : '—'}</td>
                <td>
                  <button type="button" onClick={() => toggle(row)}>{row.isActive ? 'Aktif' : 'Pasif'}</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
