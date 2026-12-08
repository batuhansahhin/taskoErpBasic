import { useEffect, useState, type FormEvent } from 'react';
import { errorText } from '../../shared/api/httpClient';
import { type CashClose, closeCashDay, getCashClose, listCashCloseHistory } from './api/financeApi';

function today() {
  return new Date().toISOString().slice(0, 10);
}

function daysAgo(days: number) {
  const date = new Date();
  date.setDate(date.getDate() - days);
  return date.toISOString().slice(0, 10);
}

function money(value: unknown) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

export function CashClosePage() {
  const [date, setDate] = useState(today);
  const [sheet, setSheet] = useState<CashClose | null>(null);
  const [counted, setCounted] = useState('');
  const [history, setHistory] = useState<CashClose[]>([]);
  const [historyFrom, setHistoryFrom] = useState(daysAgo(30));
  const [historyTo, setHistoryTo] = useState(today);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');

  const load = (nextDate: string) => {
    setError('');
    getCashClose(nextDate)
      .then(row => {
        setSheet(row);
        setCounted(row.countedCash == null ? '' : String(row.countedCash));
      })
      .catch(reason => setError(errorText(reason)));
  };

  const loadHistory = () => {
    listCashCloseHistory(historyFrom, historyTo)
      .then(rows => setHistory(rows ?? []))
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    load(date);
  }, [date]);

  useEffect(() => {
    loadHistory();
  }, [historyFrom, historyTo]);

  const expected = Number(sheet?.expectedCash || 0);
  const countedValue = counted === '' ? null : Number(counted);
  const difference = countedValue == null || Number.isNaN(countedValue) ? null : countedValue - expected;

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setError('');
    setMessage('');
    try {
      const saved = await closeCashDay({ businessDate: date, countedCash: Number(counted) });
      setSheet(saved);
      setMessage(saved.difference === 0 ? 'Kasa denk.' : `Fark ${money(saved.difference)} TL olarak kapatıldı.`);
      loadHistory();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <section>
      <div className="no-print" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '1rem' }}>
        <h2>Günü Kapat</h2>
        <button type="button" className="secondary" onClick={() => window.print()}>Yazdır</button>
      </div>
      {error && <p role="alert" className="no-print">{error}</p>}
      {message && <p id="cash-close-message" className="no-print">{message}</p>}
      <label className="no-print">
        Gün
        <input id="cash-close-date" type="date" value={date} onChange={event => setDate(event.target.value)} />
      </label>
      <div className="print-only">
        <h2>Gün sonu özeti — {date}</h2>
      </div>
      <div className="kpi-grid">
        <article className="kpi-card"><span>Nakit tahsilat</span><strong id="cash-collection">{money(sheet?.collectionCash)} TL</strong></article>
        <article className="kpi-card"><span>Beklenen nakit</span><strong id="cash-expected">{money(sheet?.expectedCash)} TL</strong></article>
        <article className="kpi-card"><span>Kart / banka</span><strong id="cash-card">{money(sheet?.cardTotal)} TL</strong></article>
      </div>
      <form id="cash-close-form" className="no-print" onSubmit={save}>
        <label>
          Sayılan nakit
          <input id="cash-counted" type="number" min="0" step="0.01" value={counted} onChange={event => setCounted(event.target.value)} required />
        </label>
        <p id="cash-difference">Fark: {difference == null ? '—' : `${money(difference)} TL`}</p>
        <button id="cash-close-save" type="submit">Kapanışı kaydet</button>
      </form>
      <div className="print-only">
        <p>Sayılan nakit: {counted === '' ? '—' : `${money(counted)} TL`}</p>
        <p>Fark: {difference == null ? '—' : `${money(difference)} TL`}</p>
        <p>Durum: {sheet?.closed ? 'Kapalı' : 'Açık'}</p>
      </div>

      <div className="no-print">
        <h3>Kapanış geçmişi</h3>
        <div className="compact-grid">
          <label>
            Başlangıç
            <input type="date" value={historyFrom} onChange={event => setHistoryFrom(event.target.value)} />
          </label>
          <label>
            Bitiş
            <input type="date" value={historyTo} onChange={event => setHistoryTo(event.target.value)} />
          </label>
        </div>
        <div className="table-scroll">
          <table id="cash-close-history">
            <thead>
              <tr>
                <th>Gün</th>
                <th>Tahsilat</th>
                <th>Beklenen</th>
                <th>Kart</th>
                <th>Sayılan</th>
                <th>Fark</th>
              </tr>
            </thead>
            <tbody>
              {history.length === 0 && <tr><td colSpan={6}>Kayıt yok.</td></tr>}
              {history.map(row => (
                <tr key={row.businessDate} onClick={() => setDate(String(row.businessDate).slice(0, 10))} style={{ cursor: 'pointer' }}>
                  <td>{String(row.businessDate).slice(0, 10)}</td>
                  <td>{money(row.collectionCash)}</td>
                  <td>{money(row.expectedCash)}</td>
                  <td>{money(row.cardTotal)}</td>
                  <td>{money(row.countedCash)}</td>
                  <td>{money(row.difference)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </section>
  );
}
