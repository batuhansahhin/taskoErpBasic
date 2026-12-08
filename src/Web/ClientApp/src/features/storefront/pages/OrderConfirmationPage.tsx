import { useState } from 'react';
import { Link, useLocation, useParams } from 'react-router-dom';
import { money } from '../../../shared/utils/formatters';

type ConfirmationState = {
  orderNumber?: string;
  total?: number;
  shippingFee?: number;
  discountAmount?: number;
  bankAccountInfo?: string | null;
};

export function OrderConfirmationPage() {
  const { documentNo = '' } = useParams();
  const location = useLocation();
  const state = (location.state as ConfirmationState | null) ?? {};
  const number = state.orderNumber || decodeURIComponent(documentNo);
  const [copied, setCopied] = useState(false);

  const copyBank = async () => {
    if (!state.bankAccountInfo) return;
    try {
      await navigator.clipboard.writeText(state.bankAccountInfo);
    } catch {
      const area = document.createElement('textarea');
      area.value = state.bankAccountInfo;
      area.setAttribute('readonly', '');
      area.style.position = 'fixed';
      area.style.left = '-9999px';
      document.body.appendChild(area);
      area.select();
      const copiedByCommand = document.execCommand('copy');
      area.remove();
      if (!copiedByCommand) return;
    }
    setCopied(true);
  };

  return (
    <section className="store-confirm">
      <h1>Siparişiniz alındı</h1>
      <p>Sipariş numaranız</p>
      <strong>{number}</strong>
      {typeof state.discountAmount === 'number' && state.discountAmount > 0 && <p>Kupon indirimi −{money(state.discountAmount)} TL</p>}
      {typeof state.shippingFee === 'number' && state.shippingFee > 0 && <p>Kargo {money(state.shippingFee)} TL</p>}
      {typeof state.total === 'number' && <p>Tutar {money(state.total)} TL</p>}
      {state.bankAccountInfo && (
        <div className="store-bank">
          <p>Havale / EFT bilgileri</p>
          <pre>{state.bankAccountInfo}</pre>
          <button type="button" onClick={copyBank}>{copied ? 'Kopyalandı' : 'Kopyala'}</button>
        </div>
      )}
      <Link to="/siparis-takip">Siparişini takip et</Link>
      <Link to="/">Alışverişe devam et</Link>
    </section>
  );
}
