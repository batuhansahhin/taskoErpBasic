import { type FormEvent, useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import type { EArchiveProvider, StockDocumentType } from '../../shared/api/enums';
import {
  type EArchiveCredential,
  type EArchivePoolItem,
  issueEArchiveInvoices,
  listEArchiveCredentials,
  listEArchivePool,
  saveEArchiveCredential,
} from './api/financeApi';

const providers: [EArchiveProvider, string][] = [
  ['TrendyolEFaturam', 'Trendyol E-Faturam'],
  ['Qnb', 'QNB'],
  ['Parasut', 'Paraşüt'],
];

const typeLabels: Partial<Record<StockDocumentType, string>> = {
  MarketplaceSale: 'Pazaryeri',
};

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

export function EArchivePoolPage() {
  const [invoiced, setInvoiced] = useState(false);
  const [rows, setRows] = useState<EArchivePoolItem[]>([]);
  const [selected, setSelected] = useState<number[]>([]);
  const [provider, setProvider] = useState<EArchiveProvider>('TrendyolEFaturam');
  const [credentials, setCredentials] = useState<EArchiveCredential[]>([]);
  const [credDraft, setCredDraft] = useState({ baseUrl: '', apiKey: '', apiSecret: '', companyOrSupplierId: '' });
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = (next = invoiced) => {
    setError('');
    listEArchivePool(next)
      .then(list => {
        setRows(list ?? []);
        setSelected([]);
      })
      .catch(reason => setError(errorText(reason)));
  };

  const loadCredentials = () => listEArchiveCredentials()
    .then(list => {
      setCredentials(list ?? []);
      const current = (list ?? []).find(item => item.provider === provider);
      setCredDraft({
        baseUrl: current?.baseUrl || '',
        apiKey: current?.apiKey || '',
        apiSecret: current?.apiSecret || '',
        companyOrSupplierId: current?.companyOrSupplierId || '',
      });
    })
    .catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load(invoiced);
  }, [invoiced]);

  useEffect(() => {
    loadCredentials();
  }, [provider]);

  const toggle = (id: number) => {
    setSelected(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id]);
  };

  const saveCredential = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    try {
      await saveEArchiveCredential({ provider, ...credDraft });
      setMessage('E-arşiv anahtarı kaydedildi.');
      await loadCredentials();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const issue = async () => {
    setError('');
    setMessage('');
    try {
      const issued = await issueEArchiveInvoices({ provider, documentIds: selected });
      setMessage(issued.map(item => `${item.documentNo} → ${item.invoiceNo}`).join(', '));
      load(false);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const currentHasKey = credentials.find(item => item.provider === provider)?.hasApiKey;

  return (
    <section>
      <h2>E-Faturalar</h2>
      {error && <p role="alert">{error}</p>}
      {message && <p id="earchive-message">{message}</p>}
      <form id="earchive-credential-form" onSubmit={saveCredential}>
        <h3>Sağlayıcı anahtarı</h3>
        <p>{currentHasKey ? 'Anahtar kayıtlı.' : 'Anahtar yok — kesim net hata verir; sahte EA-DEMO numarası üretilmez.'}</p>
        <label>
          Sağlayıcı
          <select id="earchive-cred-provider" value={provider} onChange={event => setProvider(event.target.value as EArchiveProvider)}>
            {providers.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </select>
        </label>
        <label>
          Base URL
          <input value={credDraft.baseUrl} onChange={event => setCredDraft(current => ({ ...current, baseUrl: event.target.value }))} />
        </label>
        <label>
          API key
          <input value={credDraft.apiKey} onChange={event => setCredDraft(current => ({ ...current, apiKey: event.target.value }))} />
        </label>
        <label>
          API secret
          <input type="password" autoComplete="new-password" value={credDraft.apiSecret} onChange={event => setCredDraft(current => ({ ...current, apiSecret: event.target.value }))} />
        </label>
        <label>
          Firma / satıcı no
          <input value={credDraft.companyOrSupplierId} onChange={event => setCredDraft(current => ({ ...current, companyOrSupplierId: event.target.value }))} />
        </label>
        <button type="submit" disabled={saving}>{saving ? 'Kaydediliyor' : 'Anahtarı kaydet'}</button>
      </form>
      <div className="credential-actions">
        <label>
          Liste
          <select id="earchive-filter" value={invoiced ? 'done' : 'open'} onChange={event => setInvoiced(event.target.value === 'done')}>
            <option value="open">Bekleyen</option>
            <option value="done">Faturalanan</option>
          </select>
        </label>
        {!invoiced && (
          <>
            <label>
              Sağlayıcı
              <select id="earchive-provider" value={provider} onChange={event => setProvider(event.target.value as EArchiveProvider)}>
                {providers.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </select>
            </label>
            <button id="earchive-issue" type="button" disabled={selected.length === 0} onClick={issue}>E-arşiv kes</button>
          </>
        )}
      </div>
      <div className="table-scroll">
        <table id="earchive-list">
          <thead>
            <tr>
              {!invoiced && <th></th>}
              <th>Belge</th>
              <th>Tür</th>
              <th>Müşteri</th>
              <th>Tutar</th>
              <th>Fatura</th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && <tr><td colSpan={6}>Kayıt yok.</td></tr>}
            {rows.map(row => (
              <tr key={row.id}>
                {!invoiced && (
                  <td><input type="checkbox" aria-label={`${row.documentNo} seç`} checked={selected.includes(row.id)} onChange={() => toggle(row.id)} /></td>
                )}
                <td>{row.documentNo}</td>
                <td>{typeLabels[row.documentType] ?? row.documentType}</td>
                <td>{row.customerName}</td>
                <td>{money(row.total)} TL</td>
                <td>
                  {row.invoiceNo
                    ? (row.isDemo || String(row.invoiceNo).startsWith('EA-DEMO-')
                      ? <span className="badge" title="Sahte / demo numara">{row.invoiceNo} (demo)</span>
                      : row.invoiceNo)
                    : '—'}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}
