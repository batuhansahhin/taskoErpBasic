import { type FormEvent, useEffect, useState } from 'react';
import { CBadge, CButton, CFormCheck, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { CheckSquare, FileText, KeyRound, Send, Square } from 'lucide-react';
import { errorText } from '../../shared/api/httpClient';
import type { EArchiveProvider, StockDocumentType } from '../../shared/api/enums';
import { ErpFormDrawer, ErpListView, type ErpActiveFilterChip, type ErpListColumn } from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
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

type PoolState = 'open' | 'done';
const isPoolState = oneOf<PoolState>('open', 'done');
const isProvider = oneOf<EArchiveProvider>('TrendyolEFaturam', 'Qnb', 'Parasut');

type CredentialDraft = { baseUrl: string; apiKey: string; apiSecret: string; companyOrSupplierId: string };
const blankCredential: CredentialDraft = { baseUrl: '', apiKey: '', apiSecret: '', companyOrSupplierId: '' };

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function matches(row: EArchivePoolItem, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.documentNo, row.customerName, row.invoiceNo ?? ''].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function EArchivePoolPage() {
  const [poolState, setPoolState, resetPoolState] = usePreference<PoolState>('filters.earchive.state', 'open', isPoolState);
  const [provider, setProvider] = usePreference<EArchiveProvider>('filters.earchive.provider', 'TrendyolEFaturam', isProvider);
  const invoiced = poolState === 'done';
  const [rows, setRows] = useState<EArchivePoolItem[]>([]);
  const [selected, setSelected] = useState<number[]>([]);
  const [search, setSearch] = useState('');
  const [credentials, setCredentials] = useState<EArchiveCredential[]>([]);
  const [credOpen, setCredOpen] = useState(false);
  const [credProvider, setCredProvider] = useState<EArchiveProvider>(provider);
  const [credDraft, setCredDraft] = useState<CredentialDraft>(blankCredential);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);
  const [issuing, setIssuing] = useState(false);

  const load = () => {
    setError('');
    listEArchivePool(invoiced)
      .then(list => {
        setRows(list ?? []);
        setSelected([]);
      })
      .catch(reason => setError(errorText(reason)));
  };

  const loadCredentials = () => listEArchiveCredentials()
    .then(list => setCredentials(list ?? []))
    .catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, [invoiced]);

  useEffect(() => {
    loadCredentials();
  }, []);

  useEffect(() => {
    const current = credentials.find(item => item.provider === credProvider);
    setCredDraft({
      baseUrl: current?.baseUrl || '',
      apiKey: current?.apiKey || '',
      apiSecret: current?.apiSecret || '',
      companyOrSupplierId: current?.companyOrSupplierId || '',
    });
  }, [credProvider, credentials]);

  const toggle = (id: number) => {
    setSelected(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id]);
  };

  const openCredentials = () => {
    setCredProvider(provider);
    setFormError('');
    setCredOpen(true);
  };

  const saveCredential = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaving(true);
    setFormError('');
    setMessage('');
    try {
      await saveEArchiveCredential({ provider: credProvider, ...credDraft });
      setMessage('E-arşiv anahtarı kaydedildi.');
      setCredOpen(false);
      await loadCredentials();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const issue = async (documentIds: number[]) => {
    if (documentIds.length === 0) return;
    setError('');
    setMessage('');
    setIssuing(true);
    try {
      const issued = await issueEArchiveInvoices({ provider, documentIds });
      setMessage(issued.map(item => `${item.documentNo} → ${item.invoiceNo}`).join(', '));
      load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setIssuing(false);
    }
  };

  const visibleRows = rows.filter(row => matches(row, search.trim()));
  const allSelected = visibleRows.length > 0 && visibleRows.every(row => selected.includes(row.id));
  const providerLabel = providers.find(([value]) => value === provider)?.[1] ?? provider;
  const providerHasKey = credentials.find(item => item.provider === provider)?.hasApiKey ?? false;

  const columns: ErpListColumn<EArchivePoolItem>[] = [
    ...(invoiced ? [] : [{
      key: 'select',
      label: 'Seç',
      locked: true,
      render: (row: EArchivePoolItem) => (
        <span onClick={event => event.stopPropagation()}>
          <CFormCheck aria-label={`${row.documentNo} seç`} checked={selected.includes(row.id)} onChange={() => toggle(row.id)} />
        </span>
      ),
    }]),
    { key: 'documentNo', label: 'Belge', locked: true, render: row => <span className="tasko-code-link">{row.documentNo}</span> },
    { key: 'date', label: 'Tarih', render: row => new Date(row.documentDate).toLocaleDateString('tr-TR') },
    { key: 'type', label: 'Tür', render: row => typeLabels[row.documentType] ?? row.documentType },
    { key: 'customer', label: 'Müşteri', render: row => row.customerName },
    { key: 'total', label: 'Tutar', align: 'end', render: row => `${money(row.total)} TL` },
    {
      key: 'invoice',
      label: 'Fatura',
      render: row => {
        if (!row.invoiceNo) return '—';
        if (row.isDemo || row.invoiceNo.startsWith('EA-DEMO-')) {
          return <CBadge color="warning" title="Sahte / demo numara">{row.invoiceNo} (demo)</CBadge>;
        }
        return row.invoiceNo;
      },
    },
  ];

  const activeFilters: ErpActiveFilterChip[] = invoiced
    ? [{ key: 'state', label: 'Liste: Faturalanan', onRemove: resetPoolState }]
    : [];

  return (
    <>
      <ErpListView
        storageKey="earchivePool"
        tableId="earchive-list"
        searchId="earchive-search"
        icon={<FileText size={20} strokeWidth={2.1} />}
        title="E-Faturalar"
        subtitle={invoiced ? 'E-arşiv faturası kesilmiş satış belgeleri' : 'E-arşiv faturası bekleyen satış belgeleri'}
        error={error}
        message={message}
        searchValue={search}
        searchPlaceholder="Belge no, müşteri veya fatura no ara..."
        onSearchChange={setSearch}
        drawerFilters={(
          <>
            <div>
              <CFormLabel htmlFor="earchive-filter">Liste</CFormLabel>
              <CFormSelect id="earchive-filter" size="sm" value={poolState} onChange={event => setPoolState(event.target.value as PoolState)}>
                <option value="open">Bekleyen</option>
                <option value="done">Faturalanan</option>
              </CFormSelect>
            </div>
            <div>
              <CFormLabel htmlFor="earchive-provider">Kesim sağlayıcısı</CFormLabel>
              <CFormSelect id="earchive-provider" size="sm" value={provider} onChange={event => setProvider(event.target.value as EArchiveProvider)}>
                {providers.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </CFormSelect>
            </div>
          </>
        )}
        activeFilters={activeFilters}
        onResetFilters={resetPoolState}
        headerActions={(
          <CButton id="earchive-credentials" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={openCredentials}>
            <KeyRound size={14} aria-hidden="true" />
            <span>Sağlayıcı Anahtarı</span>
          </CButton>
        )}
        toolbar={invoiced ? undefined : (
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={visibleRows.length === 0}
              onClick={() => setSelected(allSelected ? [] : visibleRows.map(row => row.id))}>
              {allSelected ? <Square size={14} aria-hidden="true" /> : <CheckSquare size={14} aria-hidden="true" />}
              <span>{allSelected ? 'Seçimi Kaldır' : 'Tümünü Seç'}</span>
            </CButton>
            <CButton id="earchive-issue" type="button" size="sm" color="primary" disabled={selected.length === 0 || issuing}
              title={providerHasKey ? undefined : `${providerLabel} için anahtar yok — kesim net hata verir`}
              onClick={() => issue(selected)}>
              <Send size={14} aria-hidden="true" />
              <span>E-Arşiv Kes ({selected.length}) · {providerLabel}</span>
            </CButton>
          </>
        )}
        columns={columns}
        rows={visibleRows}
        rowKey={row => row.id}
        emptyText="Kayıt yok."
        rowActions={invoiced ? undefined : row => [
          {
            key: 'select',
            label: selected.includes(row.id) ? 'Seçimden Çıkar' : 'Seç',
            icon: selected.includes(row.id) ? <Square size={14} aria-hidden="true" /> : <CheckSquare size={14} aria-hidden="true" />,
            onClick: () => toggle(row.id),
          },
          { key: 'issue', label: 'E-Arşiv Kes', icon: <Send size={14} aria-hidden="true" />, onClick: () => issue([row.id]) },
        ]}
      />

      <ErpFormDrawer
        visible={credOpen}
        title="Sağlayıcı Anahtarı"
        icon={<KeyRound size={16} aria-hidden="true" />}
        formId="earchive-credential-form"
        onClose={() => setCredOpen(false)}
        onSubmit={saveCredential}
        error={formError}
        saving={saving}
        submitLabel="Anahtarı Kaydet"
      >
        <p className="text-body-secondary small mb-0">
          {credentials.find(item => item.provider === credProvider)?.hasApiKey
            ? 'Anahtar kayıtlı.'
            : 'Anahtar yok — kesim net hata verir; sahte EA-DEMO numarası üretilmez.'}
        </p>
        <div>
          <CFormLabel htmlFor="earchive-cred-provider">Sağlayıcı</CFormLabel>
          <CFormSelect id="earchive-cred-provider" size="sm" value={credProvider} onChange={event => setCredProvider(event.target.value as EArchiveProvider)}>
            {providers.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </CFormSelect>
        </div>
        <div>
          <CFormLabel htmlFor="earchive-cred-url">Base URL</CFormLabel>
          <CFormInput id="earchive-cred-url" size="sm" value={credDraft.baseUrl} onChange={event => setCredDraft(current => ({ ...current, baseUrl: event.target.value }))} />
        </div>
        <div>
          <CFormLabel htmlFor="earchive-cred-key">API key</CFormLabel>
          <CFormInput id="earchive-cred-key" size="sm" value={credDraft.apiKey} onChange={event => setCredDraft(current => ({ ...current, apiKey: event.target.value }))} />
        </div>
        <div>
          <CFormLabel htmlFor="earchive-cred-secret">API secret</CFormLabel>
          <CFormInput id="earchive-cred-secret" size="sm" type="password" autoComplete="new-password" value={credDraft.apiSecret} onChange={event => setCredDraft(current => ({ ...current, apiSecret: event.target.value }))} />
        </div>
        <div>
          <CFormLabel htmlFor="earchive-cred-company">Firma / satıcı no</CFormLabel>
          <CFormInput id="earchive-cred-company" size="sm" value={credDraft.companyOrSupplierId} onChange={event => setCredDraft(current => ({ ...current, companyOrSupplierId: event.target.value }))} />
        </div>
      </ErpFormDrawer>
    </>
  );
}
