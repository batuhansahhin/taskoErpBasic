import { type FormEvent, useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import { Modal } from '../../shared/components/Modal';
import { formatDateTime } from '../../shared/utils/formatters';
import {
  type IntegrationLog,
  type MarketplaceCredential,
  createCredential,
  deleteCredential,
  listCredentials,
  listStoreLogs,
  runCredentialAction,
  updateCredential,
} from './api/marketplaceApi';

type CredentialForm = {
  id: number;
  channel: string;
  storeName: string;
  supplierOrMerchantId: string;
  apiKey: string;
  apiSecret: string;
  isActive: boolean;
  isSandbox: boolean;
  syncIntervalMinutes: number;
  hasSecret: boolean;
};

type CredentialAction = 'test' | 'sync-now';

const channels: [string, string][] = [
  ['Trendyol', 'Trendyol'],
  ['Hepsiburada', 'Hepsiburada'],
  ['Ciceksepeti', 'Çiçeksepeti'],
];

const intervals: [number, string][] = [
  [2, '2 dk'],
  [3, '3 dk'],
  [5, '5 dk (Önerilen)'],
  [10, '10 dk'],
  [15, '15 dk'],
];

const emptyForm = (): CredentialForm => ({
  id: 0,
  channel: 'Trendyol',
  storeName: '',
  supplierOrMerchantId: '',
  apiKey: '',
  apiSecret: '',
  isActive: true,
  isSandbox: true,
  syncIntervalMinutes: 5,
  hasSecret: false,
});

function when(value?: string | null) {
  return formatDateTime(value);
}

export function MarketplaceCredentialsPage() {
  const [rows, setRows] = useState<MarketplaceCredential[]>([]);
  const [form, setForm] = useState<CredentialForm>(emptyForm);
  const [open, setOpen] = useState(false);
  const [logs, setLogs] = useState<IntegrationLog[]>([]);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState('');

  const load = () => {
    listCredentials()
      .then(list => setRows(list ?? []))
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(load, []);

  const patch = <K extends keyof CredentialForm>(field: K, value: CredentialForm[K]) => setForm(current => ({ ...current, [field]: value }));
  const showSupplier = form.channel === 'Trendyol' || form.channel === 'Hepsiburada';
  const showKey = form.channel !== 'Hepsiburada';
  const showSecret = form.channel !== 'Ciceksepeti';

  const loadLogs = async (id: number) => {
    const list = await listStoreLogs(id);
    setLogs(list ?? []);
  };

  const startCreate = () => {
    setForm(emptyForm());
    setLogs([]);
    setError('');
    setMessage('');
    setOpen(true);
  };

  const edit = async (row: MarketplaceCredential) => {
    setError('');
    setMessage('');
    setForm({
      id: row.id,
      channel: row.channel,
      storeName: row.storeName ?? '',
      supplierOrMerchantId: row.supplierOrMerchantId ?? '',
      apiKey: row.channel === 'Hepsiburada' ? '' : (row.apiKey ?? ''),
      apiSecret: '',
      isActive: row.isActive,
      isSandbox: row.isSandbox,
      syncIntervalMinutes: intervals.some(([minutes]) => minutes === row.syncIntervalMinutes) ? row.syncIntervalMinutes : 5,
      hasSecret: Boolean(row.apiSecret),
    });
    setOpen(true);
    try {
      await loadLogs(row.id);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const close = () => {
    setOpen(false);
    setForm(emptyForm());
    setLogs([]);
  };

  const save = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBusy('save');
    setError('');
    setMessage('');
    const body = {
      channel: form.channel,
      storeName: form.storeName,
      supplierOrMerchantId: showSupplier ? form.supplierOrMerchantId : '',
      apiKey: showKey ? form.apiKey : '',
      apiSecret: showSecret ? form.apiSecret : '',
      isActive: form.isActive,
      isSandbox: form.isSandbox,
      syncIntervalMinutes: Number(form.syncIntervalMinutes),
    };
    try {
      if (form.id) {
        await updateCredential(form.id, body);
        setMessage('Mağaza güncellendi.');
      } else {
        await createCredential(body);
        setMessage('Mağaza eklendi.');
      }
      close();
      load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setBusy('');
    }
  };

  const remove = async () => {
    setBusy('delete');
    setError('');
    try {
      await deleteCredential(form.id);
      setMessage(`${form.storeName} silindi.`);
      close();
      load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setBusy('');
    }
  };

  const run = async (action: CredentialAction) => {
    setBusy(action);
    setError('');
    setMessage('');
    try {
      const result = await runCredentialAction(form.id, action);
      const text = result?.message
        || (result?.succeeded === false ? 'İşlem tamamlanamadı.' : null)
        || (action === 'sync-now'
          ? `${result?.pulled ?? 0} sipariş okundu, ${result?.ingested ?? 0} işlendi, ${result?.stockPushed ?? 0} stok gönderildi.`
          : 'Bağlantı kuruldu.');
      setMessage(text);
      await loadLogs(form.id);
      load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setBusy('');
    }
  };

  return (
    <section>
      <div className="page-heading">
        <h2>Mağaza Bağlantıları</h2>
        <button id="credential-add" type="button" onClick={startCreate}>+ Yeni Mağaza Ekle</button>
      </div>
      {error && !open && <p role="alert">{error}</p>}
      {message && <p id="credential-message">{message}</p>}
      <div className="table-scroll">
        <table id="credential-list">
          <thead>
            <tr>
              <th>Mağaza</th>
              <th>Platform</th>
              <th>Durum</th>
              <th>Sıklık</th>
              <th>Son eşitleme</th>
              <th>Sonraki çalışma</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && <tr><td colSpan={7}>Bağlı mağaza yok.</td></tr>}
            {rows.map(row => (
              <tr key={row.id} id={`credential-row-${row.id}`}>
                <td>{row.storeName}</td>
                <td><span className="platform-badge">{channels.find(([value]) => value === row.channel)?.[1] ?? row.channel}</span></td>
                <td>{row.isActive ? 'Aktif' : 'Pasif'}</td>
                <td>{row.syncIntervalMinutes} dk</td>
                <td>{row.lastSyncSummary || 'Henüz eşitleme yok.'}</td>
                <td>{when(row.nextSyncAt)}</td>
                <td><button id={`credential-edit-${row.id}`} type="button" className="secondary" onClick={() => edit(row)}>Düzenle</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {open && (
        <Modal title={form.id ? 'Mağazayı düzenle' : 'Yeni mağaza'} titleId="credential-title" onClose={close} wide>
          <form id="credential-form" onSubmit={save}>
            {error && <p role="alert">{error}</p>}
            <label>
              Platform
              <select id="credential-channel" value={form.channel} onChange={event => patch('channel', event.target.value)}>
                {channels.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </select>
            </label>
            <label>
              Mağaza adı
              <input id="credential-store" value={form.storeName} onChange={event => patch('storeName', event.target.value)} required />
            </label>
            {showSupplier && (
              <label>
                {form.channel === 'Hepsiburada' ? 'Mağaza ID (Merchant ID)' : 'Satıcı ID (Supplier ID)'}
                <input id="credential-supplier" value={form.supplierOrMerchantId} onChange={event => patch('supplierOrMerchantId', event.target.value)} required />
              </label>
            )}
            {showKey && (
              <label>
                {form.channel === 'Ciceksepeti' ? 'API Anahtarı (x-api-key)' : 'API Key'}
                <input id="credential-key" value={form.apiKey} autoComplete="off" onChange={event => patch('apiKey', event.target.value)} required />
              </label>
            )}
            {showSecret && (
              <label>
                {form.channel === 'Hepsiburada' ? 'Servis Anahtarı (Service Key)' : 'API Secret'}
                <input id="credential-secret" type="password" autoComplete="new-password" placeholder={form.hasSecret ? 'Kayıtlı anahtar korunur' : ''} value={form.apiSecret} onChange={event => patch('apiSecret', event.target.value)} required={!form.hasSecret} />
              </label>
            )}
            <label>
              Senkronizasyon sıklığı
              <select id="credential-interval" value={form.syncIntervalMinutes} onChange={event => patch('syncIntervalMinutes', Number(event.target.value))}>
                {intervals.map(([minutes, label]) => <option key={minutes} value={minutes}>{label}</option>)}
              </select>
            </label>
            <label className="channel-check">
              <input id="credential-sandbox" type="checkbox" checked={form.isSandbox} onChange={event => patch('isSandbox', event.target.checked)} />
              Sandbox
            </label>
            <label className="channel-check">
              <input id="credential-active" type="checkbox" checked={form.isActive} onChange={event => patch('isActive', event.target.checked)} />
              Aktif
            </label>
            {form.id > 0 && (
              <div className="store-logs">
                <h3>Son servis kayıtları</h3>
                <ul id="credential-logs">
                  {logs.length === 0 && <li>Bu mağaza için kayıt yok.</li>}
                  {logs.map(row => (
                    <li key={row.id}>
                      <span>{when(row.createdAt)}</span>
                      <span className={row.isSuccess ? 'status-ok' : 'status-bad'}>{row.isSuccess ? 'Başarılı' : 'Hata'}</span>
                      <span>{row.friendlyMessage}</span>
                    </li>
                  ))}
                </ul>
                <div className="credential-actions">
                  <button id="credential-test" type="button" className="secondary" disabled={busy === 'test'} onClick={() => run('test')}>Bağlantıyı Test Et</button>
                  <button id="credential-sync" type="button" className="secondary" disabled={busy === 'sync-now'} onClick={() => run('sync-now')}>Şimdi Eşitle</button>
                </div>
              </div>
            )}
            <div className="credential-actions">
              <button id="credential-save" type="submit" disabled={busy === 'save'}>{form.id ? 'Kaydet' : 'Yeni Mağaza Ekle'}</button>
              {form.id > 0 && <button id="credential-delete" type="button" className="secondary" disabled={busy === 'delete'} onClick={remove}>Sil</button>}
              <button type="button" className="secondary" onClick={close}>Vazgeç</button>
            </div>
          </form>
        </Modal>
      )}
    </section>
  );
}
