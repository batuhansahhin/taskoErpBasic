import { useEffect, useState } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import { money } from '../../../shared/utils/formatters';
import {
  cancelStorefrontAccountOrder,
  listStorefrontAccountOrders,
  readStorefrontSession,
  requestStorefrontReturn,
  type StorefrontAccountOrder,
} from '../api/storefrontAccountApi';
import { useStorefrontCart } from '../cart/StorefrontCart';

export function AccountOrdersPage() {
  const session = readStorefrontSession();
  const cart = useStorefrontCart();
  const navigate = useNavigate();
  const [orders, setOrders] = useState<StorefrontAccountOrder[]>([]);
  const [error, setError] = useState('');
  const [returnNotes, setReturnNotes] = useState<Record<number, string>>({});

  const load = () => listStorefrontAccountOrders().then(setOrders).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    if (session) load();
  }, [session?.accessToken]);

  if (!session) return <Navigate to="/giris" replace />;

  const cancel = async (order: StorefrontAccountOrder) => {
    setError('');
    try {
      await cancelStorefrontAccountOrder(order.id);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const requestReturn = async (order: StorefrontAccountOrder) => {
    setError('');
    try {
      await requestStorefrontReturn(order.id, returnNotes[order.id] || undefined);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const reorder = (order: StorefrontAccountOrder) => {
    order.lines.filter(line => line.slug).forEach(line => {
      cart.add({
        slug: line.slug,
        name: line.name,
        salePrice: line.unitPrice,
        stock: Math.max(1, Number(line.quantity) || 1),
        quantity: Number(line.quantity) || 1,
      });
    });
    cart.setOpen(true);
    navigate('/odeme');
  };

  return (
    <section className="store-account">
      <h1>Siparişlerim</h1>
      {error && <p role="alert">{error}</p>}
      {orders.length === 0 && <p>Henüz siparişiniz yok.</p>}
      <div className="store-account-orders">
        {orders.map(order => (
          <article key={order.id} className="store-account-card">
            <header>
              <strong>{order.orderNumber}</strong>
              <span className="badge">{order.status}</span>
            </header>
            <p>{order.orderDate} · {money(order.total)} TL</p>
            {order.stages && order.stages.length > 0 && (
              <ol className="store-track-stages" aria-label="Sipariş aşamaları">
                {order.stages.map(stage => (
                  <li key={stage.key} className={stage.current ? 'is-current' : stage.done ? 'is-done' : undefined}>
                    <span>{stage.label}</span>
                  </li>
                ))}
              </ol>
            )}
            {order.cargoTrackingCode && <p>Kargo: {order.cargoTrackingCode}</p>}
            {order.invoicePdfUrl && (
              <p>
                Fatura: <a href={order.invoicePdfUrl} target="_blank" rel="noreferrer">Faturayı görüntüle{order.invoiceNo ? ` (${order.invoiceNo})` : ''}</a>
              </p>
            )}
            {(order.wantGiftPackage || order.giftNote) && (
              <p className="store-account-gift">
                {order.wantGiftPackage ? 'Hediye paketi' : 'Hediye notu'}
                {order.giftNote ? ` — ${order.giftNote}` : ''}
              </p>
            )}
            {order.invoiceType === 'Kurumsal' && (
              <p>Fatura: {[order.companyTitle, order.taxId && `VKN ${order.taxId}`].filter(Boolean).join(' · ')}</p>
            )}
            {order.returnRequested && (
              <p className="store-account-return">İade talebi alındı{order.returnRequestNote ? ` — ${order.returnRequestNote}` : ''}</p>
            )}
            <ul>
              {order.lines.map(line => (
                <li key={`${order.id}-${line.slug}-${line.name}`}>{line.name} × {line.quantity}</li>
              ))}
            </ul>
            <div className="store-account-actions">
              {order.canCancel && <button type="button" className="secondary" onClick={() => cancel(order)}>İptal et</button>}
              {order.canRequestReturn && (
                <>
                  <label className="store-return-note">
                    İade notu
                    <input
                      maxLength={300}
                      value={returnNotes[order.id] ?? ''}
                      onChange={event => setReturnNotes(current => ({ ...current, [order.id]: event.target.value }))}
                      placeholder="Kısa açıklama"
                    />
                  </label>
                  <button type="button" className="secondary" onClick={() => requestReturn(order)}>İade talebi aç</button>
                </>
              )}
              <button type="button" onClick={() => reorder(order)}>Tekrar Sipariş Ver</button>
            </div>
          </article>
        ))}
      </div>
      <Link to="/hesabim/adreslerim">Adreslerim</Link>
    </section>
  );
}
