import { useEffect, useState } from 'react';
import { Navigate } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import { money } from '../../../shared/utils/formatters';
import {
  getB2BAccount,
  getB2BCatalog,
  placeB2BOrder,
  readB2BSession,
  type B2BAccount,
  type B2BCatalogItem,
} from '../api/b2bApi';

const entryLabels: Record<string, string> = {
  CreditSale: 'Açık hesap satış',
  Collection: 'Tahsilat',
  ReturnCredit: 'İade',
  OpeningBalance: 'Devir borç',
};

function stepQuantity(current: number, minimum: number, direction: 1 | -1) {
  if (direction > 0) return current <= 0 ? minimum : current + 1;
  if (current <= minimum) return 0;
  return current - 1;
}

function priceOf(item: B2BCatalogItem) {
  return Number(item.b2bWholesalePrice ?? (item as B2BCatalogItem & { b2BWholesalePrice?: number }).b2BWholesalePrice ?? 0);
}

function minimumOf(item: B2BCatalogItem) {
  const value = Number(item.b2bMinOrderQuantity ?? (item as B2BCatalogItem & { b2BMinOrderQuantity?: number }).b2BMinOrderQuantity ?? 1);
  return value < 1 ? 1 : value;
}

export function B2BPortalPage() {
  const session = readB2BSession();
  const [tab, setTab] = useState<'order' | 'statement'>('order');
  const [catalog, setCatalog] = useState<B2BCatalogItem[]>([]);
  const [account, setAccount] = useState<B2BAccount | null>(null);
  const [quantities, setQuantities] = useState<Record<number, number>>({});
  const [payment, setPayment] = useState<'OpenAccount' | 'Transfer'>('OpenAccount');
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const [items, card] = await Promise.all([getB2BCatalog(), getB2BAccount()]);
    setCatalog(items);
    setAccount(card);
  };

  useEffect(() => {
    if (!session) return;
    load().catch(reason => setError(errorText(reason)));
  }, [session?.sessionKey]);

  if (!session) return <Navigate to="/bayi/giris" replace />;

  const lines = catalog
    .map(item => ({ item, quantity: quantities[item.id] || 0 }))
    .filter(line => line.quantity > 0);
  const total = lines.reduce((sum, line) => sum + priceOf(line.item) * line.quantity, 0);

  const submit = async () => {
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const created = await placeB2BOrder(payment, lines.map(line => ({ productId: line.item.id, quantity: line.quantity })));
      setQuantities({});
      setMessage(`Sipariş alındı. Belge no ${created.documentNo}.`);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  return (
    <section className="b2b-board">
      <div className="b2b-limits">
        <article><span>Toplam limit</span><strong>{money(account?.creditLimit)} TL</strong></article>
        <article><span>Güncel borç</span><strong>{money(account?.currentBalance)} TL</strong></article>
        <article><span>Kalan limit</span><strong>{money(account?.remainingLimit)} TL</strong></article>
      </div>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}
      <div className="store-variants" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'order'} onClick={() => setTab('order')}>Toptan sipariş</button>
        <button type="button" role="tab" aria-selected={tab === 'statement'} onClick={() => setTab('statement')}>Hesap ekstresi</button>
      </div>

      {tab === 'order' && (
        <div className="b2b-order">
          <div className="table-scroll">
            <table id="b2b-catalog">
              <thead>
                <tr>
                  <th>Ürün</th>
                  <th>Toptan fiyat</th>
                  <th>Stok</th>
                  <th>Minimum</th>
                  <th>Miktar</th>
                </tr>
              </thead>
              <tbody>
                {catalog.length === 0 && <tr><td colSpan={5}>Toptan satışa açık ürün yok.</td></tr>}
                {catalog.map(item => {
                  const minimum = minimumOf(item);
                  const quantity = quantities[item.id] || 0;
                  const unavailable = Number(item.quantity) < minimum;
                  return (
                    <tr key={item.id}>
                      <td>{item.code} — {item.name}</td>
                      <td>{money(priceOf(item))} TL</td>
                      <td>{Number(item.quantity).toLocaleString('tr-TR')}</td>
                      <td>{minimum}</td>
                      <td>
                        <div className="b2b-stepper">
                          <button type="button" disabled={unavailable || quantity <= 0} onClick={() => setQuantities(current => ({ ...current, [item.id]: stepQuantity(quantity, minimum, -1) }))}>−</button>
                          <span>{quantity}</span>
                          <button type="button" disabled={unavailable || quantity + (quantity === 0 ? minimum : 1) > Number(item.quantity)} onClick={() => setQuantities(current => ({ ...current, [item.id]: stepQuantity(quantity, minimum, 1) }))}>+</button>
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          <aside className="store-checkout">
            <h2>Sepet özeti</h2>
            {lines.length === 0 && <p>Henüz miktar seçilmedi.</p>}
            <ul className="store-checkout-lines">
              {lines.map(line => (
                <li key={line.item.id}>
                  <span>{line.item.name} × {line.quantity}</span>
                  <strong>{money(priceOf(line.item) * line.quantity)} TL</strong>
                </li>
              ))}
            </ul>
            <p className="store-price">Toplam {money(total)} TL</p>
            <fieldset>
              <legend>Ödeme</legend>
              <label>
                <input type="radio" name="b2b-payment" checked={payment === 'OpenAccount'} onChange={() => setPayment('OpenAccount')} />
                Açık hesap
              </label>
              <label>
                <input type="radio" name="b2b-payment" checked={payment === 'Transfer'} onChange={() => setPayment('Transfer')} />
                Havale/EFT
              </label>
            </fieldset>
            <button type="button" disabled={saving || lines.length === 0} onClick={submit}>Siparişi tamamla</button>
          </aside>
        </div>
      )}

      {tab === 'statement' && (
        <div className="table-scroll">
          <table id="b2b-statement">
            <thead>
              <tr>
                <th>Tarih</th>
                <th>İşlem</th>
                <th>Belge</th>
                <th>Tutar</th>
                <th>Not</th>
              </tr>
            </thead>
            <tbody>
              {(account?.entries.length ?? 0) === 0 && <tr><td colSpan={5}>Ekstre boş.</td></tr>}
              {account?.entries.map(entry => (
                <tr key={entry.id}>
                  <td>{entry.transactionDate}</td>
                  <td>{entryLabels[entry.entryType] ?? entry.entryType}</td>
                  <td>{entry.documentNo || '—'}</td>
                  <td>{money(entry.amount)} TL</td>
                  <td>{entry.note || '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
