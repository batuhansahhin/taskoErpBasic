import { type FormEvent, useEffect, useState } from 'react';
import { CButton, CFormCheck, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { Pencil, PlugZap, Plus, RefreshCw, ScrollText, Store, Trash2 } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import {
  ErpFormShell,
  ErpListView,
  ErpStatusBadge,
  type ErpFormExtraAction,
  type ErpFormTab,
  type ErpListColumn,
} from '../../shared/components/coreui';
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

function channelLabel(value: string) {
  return channels.find(([key]) => key === value)?.[1] ?? value;
}

function matches(row: MarketplaceCredential, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.storeName, channelLabel(row.channel)].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function MarketplaceCredentialsPage() {
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<MarketplaceCredential[]>([]);
  const [search, setSearch] = useState('');
  const [form, setForm] = useState<CredentialForm>(emptyForm);
  const [open, setOpen] = useState(false);
  const [tab, setTab] = useState('general');
  const [logs, setLogs] = useState<IntegrationLog[]>([]);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [formMessage, setFormMessage] = useState('');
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
    setFormError('');
    setFormMessage('');
    setMessage('');
    setTab('general');
    setOpen(true);
  };

  const edit = async (row: MarketplaceCredential, startTab = 'general') => {
    setFormError('');
    setFormMessage('');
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
    setTab(startTab);
    setOpen(true);
    try {
      await loadLogs(row.id);
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const close = () => {
    setOpen(false);
    setForm(emptyForm());
    setLogs([]);
    setFormError('');
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setBusy('save');
    setFormError('');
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
      setFormError(errorText(reason));
    } finally {
      setBusy('');
    }
  };

  const remove = async (id: number, storeName: string) => {
    if (!window.confirm(`${storeName} mağaza bağlantısını silmek istiyor musunuz?`)) return;
    setBusy('delete');
    setError('');
    setMessage('');
    try {
      await deleteCredential(id);
      setMessage(`${storeName} silindi.`);
      if (form.id === id) close();
      load();
    } catch (reason) {
      if (open) setFormError(errorText(reason));
      else setError(errorText(reason));
    } finally {
      setBusy('');
    }
  };

  const run = async (id: number, action: CredentialAction) => {
    setBusy(action);
    setError('');
    setMessage('');
    setFormError('');
    setFormMessage('');
    try {
      const result = await runCredentialAction(id, action);
      const text = result?.message
        || (result?.succeeded === false ? 'İşlem tamamlanamadı.' : null)
        || (action === 'sync-now'
          ? `${result?.pulled ?? 0} sipariş okundu, ${result?.ingested ?? 0} işlendi, ${result?.stockPushed ?? 0} stok gönderildi.`
          : 'Bağlantı kuruldu.');
      if (open && form.id === id) {
        setFormMessage(text);
        await loadLogs(id);
      } else {
        setMessage(text);
      }
      load();
    } catch (reason) {
      if (open) setFormError(errorText(reason));
      else setError(errorText(reason));
    } finally {
      setBusy('');
    }
  };

  const columns: ErpListColumn<MarketplaceCredential>[] = [
    { key: 'store', label: 'Mağaza', locked: true, render: row => <strong>{row.storeName}</strong> },
    { key: 'channel', label: 'Platform', render: row => channelLabel(row.channel) },
    {
      key: 'status',
      label: 'Durum',
      render: row => (row.isActive ? <ErpStatusBadge tone="success" label="Aktif" /> : <ErpStatusBadge tone="secondary" label="Pasif" />),
    },
    { key: 'mode', label: 'Ortam', defaultHidden: true, render: row => (row.isSandbox ? 'Sandbox' : 'Canlı') },
    { key: 'interval', label: 'Sıklık', render: row => `${row.syncIntervalMinutes} dk` },
    { key: 'lastSync', label: 'Son eşitleme', render: row => row.lastSyncSummary || 'Henüz eşitleme yok.' },
    { key: 'nextSync', label: 'Sonraki çalışma', render: row => formatDateTime(row.nextSyncAt) },
  ];

  const generalTab = (
    <div className="d-flex flex-column gap-3">
      <div>
        <CFormLabel htmlFor="credential-channel">Platform</CFormLabel>
        <CFormSelect id="credential-channel" size="sm" value={form.channel} onChange={event => patch('channel', event.target.value)}>
          {channels.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
        </CFormSelect>
      </div>
      <div>
        <CFormLabel htmlFor="credential-store">Mağaza adı</CFormLabel>
        <CFormInput id="credential-store" size="sm" required value={form.storeName} onChange={event => patch('storeName', event.target.value)} />
      </div>
      {showSupplier && (
        <div>
          <CFormLabel htmlFor="credential-supplier">{form.channel === 'Hepsiburada' ? 'Mağaza ID (Merchant ID)' : 'Satıcı ID (Supplier ID)'}</CFormLabel>
          <CFormInput id="credential-supplier" size="sm" required value={form.supplierOrMerchantId} onChange={event => patch('supplierOrMerchantId', event.target.value)} />
        </div>
      )}
      {showKey && (
        <div>
          <CFormLabel htmlFor="credential-key">{form.channel === 'Ciceksepeti' ? 'API Anahtarı (x-api-key)' : 'API Key'}</CFormLabel>
          <CFormInput id="credential-key" size="sm" autoComplete="off" required value={form.apiKey} onChange={event => patch('apiKey', event.target.value)} />
        </div>
      )}
      {showSecret && (
        <div>
          <CFormLabel htmlFor="credential-secret">{form.channel === 'Hepsiburada' ? 'Servis Anahtarı (Service Key)' : 'API Secret'}</CFormLabel>
          <CFormInput
            id="credential-secret"
            size="sm"
            type="password"
            autoComplete="new-password"
            placeholder={form.hasSecret ? 'Kayıtlı anahtar korunur' : ''}
            required={!form.hasSecret}
            value={form.apiSecret}
            onChange={event => patch('apiSecret', event.target.value)}
          />
        </div>
      )}
    </div>
  );

  const detailTab = (
    <div className="d-flex flex-column gap-3">
      <div>
        <CFormLabel htmlFor="credential-interval">Senkronizasyon sıklığı</CFormLabel>
        <CFormSelect id="credential-interval" size="sm" value={form.syncIntervalMinutes} onChange={event => patch('syncIntervalMinutes', Number(event.target.value))}>
          {intervals.map(([minutes, label]) => <option key={minutes} value={minutes}>{label}</option>)}
        </CFormSelect>
      </div>
      <CFormCheck id="credential-sandbox" label="Sandbox (test ortamı)" checked={form.isSandbox} onChange={event => patch('isSandbox', event.target.checked)} />
      <CFormCheck id="credential-active" label="Aktif" checked={form.isActive} onChange={event => patch('isActive', event.target.checked)} />
    </div>
  );

  const logsTab = (
    <ul id="credential-logs" className="list-unstyled d-flex flex-column gap-2 mb-0">
      {logs.length === 0 && <li className="text-body-secondary">Bu mağaza için kayıt yok.</li>}
      {logs.map(row => (
        <li key={row.id} className="d-flex flex-wrap align-items-center gap-2 border-bottom pb-2">
          <small className="text-body-secondary">{formatDateTime(row.createdAt)}</small>
          {row.isSuccess ? <ErpStatusBadge tone="success" label="Başarılı" /> : <ErpStatusBadge tone="danger" label="Hata" />}
          <span>{row.friendlyMessage}</span>
        </li>
      ))}
    </ul>
  );

  const tabs: ErpFormTab[] = [
    { key: 'general', label: 'Genel Bilgiler', content: generalTab },
    { key: 'detail', label: 'Detay Bilgiler', content: detailTab },
    ...(form.id > 0 ? [{ key: 'logs', label: 'Servis Kayıtları', icon: <ScrollText size={15} aria-hidden="true" />, content: logsTab }] : []),
  ];

  const extraActions: ErpFormExtraAction[] = form.id > 0
    ? [
        { key: 'test', label: 'Bağlantıyı Test Et', icon: <PlugZap size={14} aria-hidden="true" />, disabled: busy === 'test', onClick: () => run(form.id, 'test') },
        { key: 'sync', label: 'Şimdi Eşitle', icon: <RefreshCw size={14} aria-hidden="true" />, disabled: busy === 'sync-now', onClick: () => run(form.id, 'sync-now') },
        { key: 'delete', label: 'Mağazayı Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, disabled: busy === 'delete', onClick: () => remove(form.id, form.storeName) },
      ]
    : [];

  const showList = !open || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="marketplaceCredentials"
          tableId="credential-list"
          searchId="credential-search"
          icon={<Store size={20} strokeWidth={2.1} />}
          title="Mağaza Bağlantıları"
          subtitle="Pazaryeri API anahtarları, senkronizasyon sıklığı ve son eşitleme durumu"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Mağaza veya platform ara..."
          onSearchChange={setSearch}
          headerActions={(
            <CButton id="credential-add" type="button" size="sm" color="primary" onClick={startCreate}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Mağaza</span>
            </CButton>
          )}
          columns={columns}
          rows={rows.filter(row => matches(row, search.trim()))}
          rowKey={row => row.id}
          onRowClick={row => edit(row)}
          emptyText="Bağlı mağaza yok."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => edit(row) },
            { key: 'logs', label: 'Servis Kayıtları', icon: <ScrollText size={14} aria-hidden="true" />, onClick: () => edit(row, 'logs') },
            { type: 'divider', key: 'div-1' },
            { key: 'test', label: 'Bağlantıyı Test Et', icon: <PlugZap size={14} aria-hidden="true" />, onClick: () => run(row.id, 'test') },
            { key: 'sync', label: 'Şimdi Eşitle', icon: <RefreshCw size={14} aria-hidden="true" />, onClick: () => run(row.id, 'sync-now') },
            { type: 'divider', key: 'div-2' },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row.id, row.storeName) },
          ]}
        />
      )}

      <ErpFormShell
        visible={open}
        icon={<Store size={18} aria-hidden="true" />}
        breadcrumb={['Satış Kanalları', 'Mağaza Bağlantıları']}
        title={form.id ? form.storeName || 'Mağaza' : 'Yeni Mağaza'}
        subtitle={form.id ? `${channelLabel(form.channel)} bağlantısı` : 'Pazaryeri API bilgileriyle mağaza bağlayın.'}
        statusBadge={form.id ? (form.isActive ? { tone: 'success', label: 'Aktif' } : { tone: 'secondary', label: 'Pasif' }) : undefined}
        tabs={tabs}
        activeTab={tab}
        onTabChange={setTab}
        formId="credential-form"
        saveButtonId="credential-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        message={formMessage}
        saving={busy === 'save'}
        extraActions={extraActions}
      />
    </>
  );
}
