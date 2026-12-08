import { Fragment, useEffect, useState } from 'react';
import { markLogsSeen } from '../../app/menuState';
import type { MarketplaceOperationType } from '../../shared/api/enums';
import { type IntegrationLog, type MarketplaceCredential, listCredentials, listIntegrationLogs } from './api/marketplaceApi';

const channels = [
  ['', 'Tümü'],
  ['Trendyol', 'Trendyol'],
  ['Hepsiburada', 'Hepsiburada'],
  ['Ciceksepeti', 'Çiçeksepeti'],
];

const operations: Record<MarketplaceOperationType, string> = {
  OrderPull: 'Sipariş çekme',
  StockPush: 'Stok gönderme',
  ConnectionTest: 'Bağlantı testi',
};

export function IntegrationLogsPage() {
  const [channel, setChannel] = useState('');
  const [storeId, setStoreId] = useState('');
  const [stores, setStores] = useState<MarketplaceCredential[]>([]);
  const [status, setStatus] = useState('all');
  const [date, setDate] = useState('');
  const [rows, setRows] = useState<IntegrationLog[]>([]);
  const [openId, setOpenId] = useState<number | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    listCredentials()
      .then(list => setStores(list ?? []))
      .catch(() => setStores([]));
  }, []);

  useEffect(() => {
    const params = new URLSearchParams();
    if (channel) params.set('channel', channel);
    if (storeId) params.set('credentialId', storeId);
    if (status === 'ok') params.set('succeeded', 'true');
    if (status === 'error') params.set('succeeded', 'false');
    if (date) params.set('date', date);
    const query = params.toString();
    listIntegrationLogs(query)
      .then(list => {
        const rows = list ?? [];
        setRows(rows);
        setError('');
        markLogsSeen(rows.filter(row => row.isSuccess === false).map(row => Number(row.id)));
      })
      .catch(() => {
        setRows([]);
        setError('Loglar alınamadı.');
      });
  }, [channel, storeId, status, date]);

  return (
    <section>
      <h2>İşlem Kayıtları</h2>
      {error && <p role="alert">{error}</p>}
      <div className="credential-actions">
        <label>
          Platform
          <select id="log-channel" value={channel} onChange={event => setChannel(event.target.value)}>
            {channels.map(([value, label]) => <option key={value || 'all'} value={value}>{label}</option>)}
          </select>
        </label>
        <label>
          Mağaza
          <select id="log-store" value={storeId} onChange={event => setStoreId(event.target.value)}>
            <option value="">Tümü</option>
            {stores.map(store => <option key={store.id} value={store.id}>{store.storeName}</option>)}
          </select>
        </label>
        <label>
          Durum
          <select id="log-status" value={status} onChange={event => setStatus(event.target.value)}>
            <option value="all">Tümü</option>
            <option value="error">Hatalı</option>
            <option value="ok">Başarılı</option>
          </select>
        </label>
        <label>
          Tarih
          <input id="log-date" type="date" value={date} onChange={event => setDate(event.target.value)} />
        </label>
      </div>
      <div className="table-scroll">
        <table id="log-list">
          <thead>
            <tr>
              <th>Zaman</th>
              <th>Platform</th>
              <th>Mağaza</th>
              <th>İşlem</th>
              <th>Sonuç</th>
              <th>Mesaj</th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && !error && <tr><td colSpan={6}>Log yok.</td></tr>}
            {rows.map(row => (
              <Fragment key={row.id}>
                <tr onClick={() => setOpenId(current => current === row.id ? null : row.id)}>
                  <td>{new Date(row.createdAt).toLocaleString('tr-TR')}</td>
                  <td>{row.channel}</td>
                  <td>{row.storeName}</td>
                  <td>{operations[row.operationType] ?? row.operationType}</td>
                  <td>{row.isSuccess ? 'Başarılı' : 'Hata'}</td>
                  <td>{row.friendlyMessage}</td>
                </tr>
                {openId === row.id && (
                  <tr key={`${row.id}-detail`}>
                    <td colSpan={6}>
                      <pre id="log-detail">{row.technicalDetail || 'Teknik ayrıntı yok.'}</pre>
                    </td>
                  </tr>
                )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}
