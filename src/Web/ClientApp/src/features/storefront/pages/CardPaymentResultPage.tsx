import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { completeCardPayment } from '../api/storefrontApi';
import { storefrontError } from '../StorefrontLayout';

export function CardPaymentResultPage() {
  const [params] = useSearchParams();
  const [status, setStatus] = useState<'loading' | 'ok' | 'fail'>('loading');
  const [orderNumber, setOrderNumber] = useState('');
  const [message, setMessage] = useState('');

  useEffect(() => {
    const token = params.get('token') || undefined;
    const orderIdRaw = params.get('orderId');
    const orderId = orderIdRaw ? Number(orderIdRaw) : undefined;
    const failed = params.get('status') === 'failed' || params.get('demo') === '0';
    completeCardPayment({
      token,
      orderId: Number.isFinite(orderId) ? orderId : undefined,
      status: failed ? 'failed' : 'success',
    })
      .then(result => {
        setOrderNumber(result.orderNumber);
        setMessage(result.message || '');
        setStatus(result.paymentStatus === 'Paid' || result.paymentStatus === 2 ? 'ok' : 'fail');
      })
      .catch(reason => {
        setMessage(storefrontError(reason));
        setStatus('fail');
      });
  }, [params]);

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
