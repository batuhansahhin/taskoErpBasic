import { useState, type FormEvent } from 'react';
import { errorText } from '../../../shared/api/httpClient';
import { money } from '../../../shared/utils/formatters';
import { cancelStorefrontOrder, trackStorefrontOrder, type TrackedOrder } from '../api/storefrontApi';

export function OrderTrackingPage() {
  const [orderNumber, setOrderNumber] = useState('');
  const [phone, setPhone] = useState('');
  const [order, setOrder] = useState<TrackedOrder | null>(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const lookup = async (event?: FormEvent) => {
    event?.preventDefault();
    setBusy(true);
    setError('');
    try {
      setOrder(await trackStorefrontOrder(orderNumber.trim(), phone.trim()));
    } catch (reason) {
      setOrder(null);
      setError(errorText(reason));
    } finally {
      setBusy(false);
    }
  };

  const cancel = async () => {
    setBusy(true);
    setError('');
    try {
      setOrder(await cancelStorefrontOrder(orderNumber.trim(), phone.trim()));
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="store-track">
      <h1>Sipariş Takip</h1>
      <form onSubmit={lookup}>
        <label>
          Sipariş numarası
          <input id="track-order-number" required maxLength={64} value={orderNumber} onChange={event => setOrderNumber(event.target.value)} />
        </label>
        <label>
          Telefon
          <input id="track-phone" required maxLength={32} value={phone} onChange={event => setPhone(event.target.value)} />
        </label>
        <button id="track-submit" type="submit" disabled={busy}>Sorgula</button>
      </form>
      {error && <p role="alert">{error}</p>}
      {order && (
        <article>
          <p>Durum <strong id="track-status">{order.status}</strong></p>
          {order.stages && order.stages.length > 0 && (
            <ol className="store-track-stages" aria-label="Sipariş aşamaları">
              {order.stages.map(stage => (
                <li key={stage.key} className={stage.current ? 'is-current' : stage.done ? 'is-done' : undefined}>
                  <span>{stage.label}</span>
                </li>
              ))}
            </ol>
          )}
          {order.deliveryMethod === 'StorePickup' && <p>Teslimat: <strong>Mağazadan teslim</strong></p>}
          {order.carrierName && <p>Taşıyıcı <strong>{order.carrierName}</strong></p>}
          {order.cargoTrackingCode && (
            <p>
              Kargo takip kodu{' '}
              {order.trackingUrl
                ? <a href={order.trackingUrl} target="_blank" rel="noreferrer"><strong>{order.cargoTrackingCode}</strong></a>
                : <strong>{order.cargoTrackingCode}</strong>}
            </p>
          )}
          {order.invoicePdfUrl && (
            <p>
              Fatura{' '}
              <a href={order.invoicePdfUrl} target="_blank" rel="noreferrer"><strong>Faturayı görüntüle{order.invoiceNo ? ` (${order.invoiceNo})` : ''}</strong></a>
            </p>
          )}
          <table>
            <thead>
              <tr><th>Ürün</th><th>Adet</th><th>Birim fiyat</th></tr>
            </thead>
            <tbody>
              {order.lines.map(line => (
                <tr key={`${line.name}-${line.unitPrice}`}>
                  <td>{line.name}</td>
                  <td>{line.quantity}</td>
                  <td>{money(line.unitPrice)} TL</td>
                </tr>
              ))}
            </tbody>
          </table>
          {order.shippingFee > 0 && <p>Kargo {money(order.shippingFee)} TL</p>}
          <p>Toplam {money(order.total)} TL</p>
          {order.canCancel && (
            <button id="track-cancel" type="button" className="secondary" disabled={busy} onClick={cancel}>Siparişi iptal et</button>
          )}
        </article>
      )}
    </section>
  );
}
