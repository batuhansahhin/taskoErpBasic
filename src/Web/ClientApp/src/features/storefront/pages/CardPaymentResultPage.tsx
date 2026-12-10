import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { completeCardPayment } from '../api/storefrontApi';
import { storefrontError } from '../StorefrontLayout';

const checkIntervalMs = 3000;
const maxChecks = 20;

export function CardPaymentResultPage() {
  const [params] = useSearchParams();
  const [status, setStatus] = useState<'loading' | 'pending' | 'ok' | 'fail'>('loading');
  const [orderNumber, setOrderNumber] = useState('');
  const [message, setMessage] = useState('');

  useEffect(() => {
    const token = params.get('token') || undefined;
    const orderIdRaw = params.get('orderId');
    const orderId = orderIdRaw ? Number(orderIdRaw) : undefined;
    const failed = params.get('status') === 'failed' || params.get('demo') === '0';
    let cancelled = false;
    let timer: number | undefined;
    let attempts = 0;

    // Gerçek modda sipariş PayTR bildirimiyle onaylanır; sayfa yalnız durumu okur ve bildirim gelene kadar tekrar sorar.
    const check = () => {
      completeCardPayment({
        token,
        orderId: Number.isFinite(orderId) ? orderId : undefined,
        status: failed ? 'failed' : 'success',
      })
        .then(result => {
          if (cancelled) return;
          setOrderNumber(result.orderNumber);
          setMessage(result.message || '');
          const paid = result.paymentStatus === 'Paid' || result.paymentStatus === 2;
          const pending = result.paymentStatus === 'Pending' || result.paymentStatus === 1;
          if (pending && attempts < maxChecks) {
            attempts += 1;
            setStatus('pending');
            timer = window.setTimeout(check, checkIntervalMs);
            return;
          }
          setStatus(paid ? 'ok' : pending ? 'pending' : 'fail');
        })
        .catch(reason => {
          if (cancelled) return;
          setMessage(storefrontError(reason));
          setStatus('fail');
        });
    };
    check();

    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [params]);

  if (status === 'pending') {
    return (
      <section>
        <h1>Kart ödemesi</h1>
        <p>Ödeme onayı bekleniyor. Bu sayfa kendini yeniler; sipariş durumunu sipariş takibinden de görebilirsiniz.</p>
        {orderNumber && <Link to={`/siparis/${encodeURIComponent(orderNumber)}`}>Sipariş özetine git</Link>}
      </section>
    );
  }

  if (status === 'loading') {
    return (
      <section>
        <h1>Kart ödemesi</h1>
        <p>Ödeme doğrulanıyor…</p>
      </section>
    );
  }

  if (status === 'ok') {
    return (
      <section>
        <h1>Ödeme alındı</h1>
        <p>Sipariş {orderNumber} için kart ödemesi tamamlandı.</p>
        {message && <p>{message}</p>}
        <Link to={`/siparis/${encodeURIComponent(orderNumber)}`}>Sipariş özetine git</Link>
      </section>
    );
  }

  return (
    <section>
      <h1>Ödeme tamamlanamadı</h1>
      <p role="alert">{message || 'Kart ödemesi başarısız.'}</p>
      <Link to="/odeme">Ödemeye dön</Link>
    </section>
  );
}
