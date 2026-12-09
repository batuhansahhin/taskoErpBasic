import { useEffect, useState } from 'react';
import { CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { Eye, ScrollText } from 'lucide-react';
import { markLogsSeen } from '../../app/menuState';
import type { MarketplaceOperationType } from '../../shared/api/enums';
import {
  ErpListView,
  ErpQuickModal,
  ErpStatusBadge,
  type ErpActiveFilterChip,
  type ErpListColumn,
} from '../../shared/components/coreui';
import { isString, oneOf, usePreference } from '../../shared/storage/preferences';
import { type IntegrationLog, type MarketplaceCredential, listCredentials, listIntegrationLogs } from './api/marketplaceApi';

const channels: [string, string][] = [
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

type LogStatus = 'all' | 'ok' | 'error';
const isLogStatus = oneOf<LogStatus>('all', 'ok', 'error');

function matches(row: IntegrationLog, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.storeName, row.friendlyMessage ?? '', row.channel].some(value => String(value).toLocaleLowerCase('tr-TR').includes(needle));
}

export function IntegrationLogsPage() {
  const [channel, setChannel, resetChannel] = usePreference('filters.integrationLogs.channel', '', isString);
  const [storeId, setStoreId, resetStoreId] = usePreference('filters.integrationLogs.store', '', isString);
  const [status, setStatus, resetStatus] = usePreference<LogStatus>('filters.integrationLogs.status', 'all', isLogStatus);
  const [date, setDate] = useState('');
  const [stores, setStores] = useState<MarketplaceCredential[]>([]);
  const [rows, setRows] = useState<IntegrationLog[]>([]);
  const [search, setSearch] = useState('');
  const [detail, setDetail] = useState<IntegrationLog | null>(null);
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
    listIntegrationLogs(params.toString())
      .then(list => {
        const next = list ?? [];
        setRows(next);
        setError('');
        markLogsSeen(next.filter(row => row.isSuccess === false).map(row => Number(row.id)));
      })
      .catch(() => {
        setRows([]);
        setError('Loglar alınamadı.');
      });
  }, [channel, storeId, status, date]);

  const resetAll = () => {
    resetChannel();
    resetStoreId();
    resetStatus();
    setDate('');
  };

  const storeName = stores.find(store => String(store.id) === storeId)?.storeName ?? storeId;
  const activeFilters: ErpActiveFilterChip[] = [
    ...(channel ? [{ key: 'channel', label: `Platform: ${channels.find(([value]) => value === channel)?.[1] ?? channel}`, onRemove: resetChannel }] : []),
    ...(storeId ? [{ key: 'store', label: `Mağaza: ${storeName}`, onRemove: resetStoreId }] : []),
    ...(status !== 'all' ? [{ key: 'status', label: `Durum: ${status === 'ok' ? 'Başarılı' : 'Hatalı'}`, onRemove: resetStatus }] : []),
    ...(date ? [{ key: 'date', label: `Tarih: ${new Date(date).toLocaleDateString('tr-TR')}`, onRemove: () => setDate('') }] : []),
  ];

  const columns: ErpListColumn<IntegrationLog>[] = [
    { key: 'time', label: 'Zaman', locked: true, render: row => new Date(row.createdAt).toLocaleString('tr-TR') },
    { key: 'channel', label: 'Platform', render: row => row.channel },
    { key: 'store', label: 'Mağaza', render: row => row.storeName },
    { key: 'operation', label: 'İşlem', render: row => operations[row.operationType] ?? row.operationType },
    {
      key: 'result',
      label: 'Sonuç',
      render: row => (row.isSuccess ? <ErpStatusBadge tone="success" label="Başarılı" /> : <ErpStatusBadge tone="danger" label="Hata" />),
    },
    { key: 'message', label: 'Mesaj', render: row => row.friendlyMessage },
  ];

  return (
    <>
      <ErpListView
        storageKey="integrationLogs"
        tableId="log-list"
        searchId="log-search"
        icon={<ScrollText size={20} strokeWidth={2.1} />}
        title="İşlem Kayıtları"
        subtitle="Pazaryeri sipariş çekme, stok gönderme ve bağlantı testi kayıtları"
        error={error}
        searchValue={search}
        searchPlaceholder="Mağaza, platform veya mesaj ara..."
        onSearchChange={setSearch}
        drawerFilters={(
          <>
            <div>
              <CFormLabel htmlFor="log-channel">Platform</CFormLabel>
              <CFormSelect id="log-channel" size="sm" value={channel} onChange={event => setChannel(event.target.value)}>
                {channels.map(([value, label]) => <option key={value || 'all'} value={value}>{label}</option>)}
              </CFormSelect>
            </div>
            <div>
              <CFormLabel htmlFor="log-store">Mağaza</CFormLabel>
              <CFormSelect id="log-store" size="sm" value={storeId} onChange={event => setStoreId(event.target.value)}>
                <option value="">Tümü</option>
                {stores.map(store => <option key={store.id} value={String(store.id)}>{store.storeName}</option>)}
              </CFormSelect>
            </div>
            <div>
              <CFormLabel htmlFor="log-status">Durum</CFormLabel>
              <CFormSelect id="log-status" size="sm" value={status} onChange={event => setStatus(event.target.value as LogStatus)}>
                <option value="all">Tümü</option>
                <option value="error">Hatalı</option>
                <option value="ok">Başarılı</option>
              </CFormSelect>
            </div>
            <div>
              <CFormLabel htmlFor="log-date">Tarih</CFormLabel>
              <CFormInput id="log-date" size="sm" type="date" value={date} onChange={event => setDate(event.target.value)} />
            </div>
          </>
        )}
        activeFilters={activeFilters}
        onResetFilters={resetAll}
        columns={columns}
        rows={rows.filter(row => matches(row, search.trim()))}
        rowKey={row => row.id}
        onRowClick={setDetail}
        emptyText="Log yok."
        rowActions={row => [
          { key: 'view', label: 'İncele', icon: <Eye size={14} aria-hidden="true" />, onClick: () => setDetail(row) },
        ]}
      />

      <ErpQuickModal
        visible={detail !== null}
        size="lg"
        title={detail ? `${operations[detail.operationType] ?? detail.operationType} · ${detail.storeName}` : ''}
        subtitle={detail ? new Date(detail.createdAt).toLocaleString('tr-TR') : undefined}
        onClose={() => setDetail(null)}
      >
        {detail && (
          <div className="d-flex flex-column gap-2">
            <div>{detail.isSuccess ? <ErpStatusBadge tone="success" label="Başarılı" /> : <ErpStatusBadge tone="danger" label="Hata" />}</div>
            <p className="mb-0">{detail.friendlyMessage}</p>
            <pre id="log-detail" className="small bg-body-tertiary border rounded p-2 mb-0" style={{ whiteSpace: 'pre-wrap', maxHeight: 360, overflow: 'auto' }}>
              {detail.technicalDetail || 'Teknik ayrıntı yok.'}
            </pre>
          </div>
        )}
      </ErpQuickModal>
    </>
  );
}
