import { type FormEvent, useEffect, useState } from 'react';
import { CBadge, CButton, CButtonGroup, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { AlertTriangle, Ban, FileText, KeyRound, RotateCw, Send } from 'lucide-react';
import { errorText } from '../../shared/api/httpClient';
import type { EArchiveProvider } from '../../shared/api/enums';
import { ErpFormDrawer, ErpListView, ErpQuickModal, type ErpActiveFilterChip, type ErpListColumn } from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import {
  type EArchiveCredential,
  type EArchivePoolCounts,
  type EArchivePoolItem,
  type EArchivePoolStatus,
  cancelEArchiveInvoice,
  getEArchivePoolCounts,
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

const isPoolStatus = oneOf<EArchivePoolStatus>('Pending', 'Issued', 'Failed');
const statusTabs: [EArchivePoolStatus, string][] = [
  ['Pending', 'Bekleyenler'],
  ['Issued', 'Kesilenler'],
  ['Failed', 'Hatalılar'],
];

function receiverLabel(row: EArchivePoolItem) {
  if (row.receiverTaxNumberMissing) return 'Nihai tüketici';
  return row.receiverTaxNumber.length === 10 ? `VKN ${row.receiverTaxNumber}` : `TCKN ${row.receiverTaxNumber}`;
}
const isProvider = oneOf<EArchiveProvider>('TrendyolEFaturam', 'Qnb', 'Parasut');

type CredentialDraft = { baseUrl: string; apiKey: string; apiSecret: string; companyOrSupplierId: string };
const blankCredential: CredentialDraft = { baseUrl: '', apiKey: '', apiSecret: '', companyOrSupplierId: '' };

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function matches(row: EArchivePoolItem, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.documentNo, row.customerName, row.invoiceNo ?? '', row.channel, row.sourceDocumentNo ?? ''].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function EArchivePoolPage() {
  const [status, setStatus] = usePreference<EArchivePoolStatus>('filters.earchive.status', 'Pending', isPoolStatus);
  const [counts, setCounts] = useState<EArchivePoolCounts>({ pending: 0, issued: 0, failed: 0 });
  const [errorRow, setErrorRow] = useState<EArchivePoolItem | null>(null);
  const [provider, setProvider] = usePreference<EArchiveProvider>('filters.earchive.provider', 'TrendyolEFaturam', isProvider);
  const [rows, setRows] = useState<EArchivePoolItem[]>([]);
  const [cancelling, setCancelling] = useState<EArchivePoolItem | null>(null);
  const [cancelReason, setCancelReason] = useState('');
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
    listEArchivePool(status)
      .then(list => setRows(list ?? []))
      .catch(reason => setError(errorText(reason)));
    getEArchivePoolCounts()
      .then(setCounts)
      .catch(reason => setError(errorText(reason)));
  };

  const loadCredentials = () => listEArchiveCredentials()
    .then(list => setCredentials(list ?? []))
    .catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, [status]);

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
      const results = await issueEArchiveInvoices({ provider, documentIds });
      const done = results.filter(item => item.success);
      const failed = results.filter(item => !item.success);
      if (done.length > 0) {
        setMessage(`${done.length} fatura kesildi: ${done.map(item => `${item.documentNo} → ${item.invoiceNo}`).join(', ')}`);
      }
      if (failed.length > 0) {
        setError(`${failed.length} belge kesilemedi ve Hatalılar sekmesine taşındı: ${failed.map(item => `${item.documentNo} (${item.error ?? 'bilinmeyen hata'})`).join('; ')}`);
      }
      load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setIssuing(false);
    }
  };

  const cancel = async () => {
    if (!cancelling) return;
    setFormError('');
    setSaving(true);
    try {
      await cancelEArchiveInvoice(cancelling.id, cancelReason.trim() || null);
      setMessage(`${cancelling.documentNo} faturası (${cancelling.invoiceNo}) iptal edildi; belge yeniden faturalanabilir.`);
      setCancelling(null);
      load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const visibleRows = rows.filter(row => matches(row, search.trim()));
  const providerLabel = providers.find(([value]) => value === provider)?.[1] ?? provider;
  const providerHasKey = credentials.find(item => item.provider === provider)?.hasApiKey ?? false;

  const columns: ErpListColumn<EArchivePoolItem>[] = [
    { key: 'documentNo', label: 'Belge', locked: true, render: row => <span className="tasko-code-link">{row.documentNo}</span> },
    { key: 'date', label: 'Tarih', sortValue: row => row.documentDate, render: row => new Date(row.documentDate).toLocaleDateString('tr-TR') },
    {
      key: 'due',
      label: 'Son Fatura Günü',
      sortValue: row => row.invoiceDueDate,
      render: row => {
        const due = new Date(row.invoiceDueDate).toLocaleDateString('tr-TR');
        if (row.isInvoiced) return due;
        if (row.isOverdue) return <CBadge color="danger" title="Teslimden itibaren 7 gün geçti">{due} · Gecikti</CBadge>;
        if (row.isDueSoon) return <CBadge color="warning" title="Son fatura gününe 2 gün veya daha az kaldı">{due} · Yaklaşıyor</CBadge>;
        return due;
      },
    },
    { key: 'channel', label: 'Kanal', render: row => row.channel },
    {
      key: 'source',
      label: 'Bağlı Satış',
      render: row => (row.sourceDocumentNo ? `${row.sourceDocumentNo}${row.sourceInvoiceNo ? ` · ${row.sourceInvoiceNo}` : ''}` : '—'),
    },
    {
      key: 'customer',
      label: 'Müşteri',
      sortValue: row => row.customerName,
      render: row => (
        <span className="d-inline-flex align-items-center gap-1">
          <span>{row.customerName}</span>
          <span className="small text-body-secondary">· {receiverLabel(row)}</span>
          {row.receiverTaxNumberMissing && (
            <span className="text-warning" title="VKN/TCKN kayıtlı değil; fatura 11111111111 ile nihai tüketiciye kesilir">
              <AlertTriangle size={14} aria-label="Vergi/kimlik numarası eksik" />
            </span>
          )}
        </span>
      ),
    },
    { key: 'total', label: 'Tutar', align: 'end', render: row => `${money(row.total)} TL` },
    {
      key: 'invoice',
      label: 'Fatura',
      render: row => {
        if (row.error && !row.isInvoiced) {
          return <CBadge color="danger" title={row.error}>Hata</CBadge>;
        }
        if (!row.invoiceNo) {
          if (!row.cancelledInvoiceNo) return <CBadge color="secondary">Bekliyor</CBadge>;
          return row.cancelledInvoiceNo
            ? <span className="small text-body-secondary" title="İptal edilen fatura">İptal: {row.cancelledInvoiceNo}</span>
            : '—';
        }
        if (row.isDemo || row.invoiceNo.startsWith('EA-DEMO-')) {
          return <CBadge color="warning" title="Sahte / demo numara">{row.invoiceNo} (demo)</CBadge>;
        }
        return (
          <span className="d-inline-flex align-items-center gap-1">
            <CBadge color="success">Kesildi</CBadge>
            <span>{row.invoiceNo}</span>
          </span>
        );
      },
    },
  ];

  const activeFilters: ErpActiveFilterChip[] = [];
  const countFor = (value: EArchivePoolStatus) => (value === 'Pending' ? counts.pending : value === 'Issued' ? counts.issued : counts.failed);

  return (
    <>
      <ErpListView
        storageKey="earchivePool"
        tableId="earchive-list"
        searchId="earchive-search"
        icon={<FileText size={20} strokeWidth={2.1} />}
        title="E-Faturalar"
        subtitle="Mağaza, vitrin ve pazaryeri satışları ile faturalı satışların iadeleri; seçip tek tıkla e-arşiv kesin"
        error={error}
        message={message}
        searchValue={search}
        searchPlaceholder="Belge no, müşteri veya fatura no ara..."
        onSearchChange={setSearch}
        drawerFilters={(
          <>
            <div>
              <CFormLabel htmlFor="earchive-provider">Kesim sağlayıcısı</CFormLabel>
              <CFormSelect id="earchive-provider" size="sm" value={provider} onChange={event => setProvider(event.target.value as EArchiveProvider)}>
                {providers.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </CFormSelect>
            </div>
          </>
        )}
        activeFilters={activeFilters}
        toolbar={(
          <CButtonGroup size="sm" role="tablist" aria-label="Fatura durumu">
            {statusTabs.map(([value, label]) => (
              <CButton
                key={value}
                id={`earchive-tab-${value.toLowerCase()}`}
                type="button"
                role="tab"
                aria-selected={status === value}
                color={status === value ? 'primary' : 'light'}
                className={status === value ? undefined : 'tasko-btn-outline'}
                onClick={() => setStatus(value)}
              >
                {label} ({countFor(value)})
              </CButton>
            ))}
          </CButtonGroup>
        )}
        headerActions={(
          <CButton id="earchive-credentials" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={openCredentials}>
            <KeyRound size={14} aria-hidden="true" />
            <span>Sağlayıcı Anahtarı</span>
          </CButton>
        )}
        selectionActions={status === 'Issued' ? undefined : chosen => (
          <CButton id="earchive-issue" type="button" size="sm" color="primary" disabled={chosen.length === 0 || issuing}
            title={providerHasKey ? undefined : `${providerLabel} için anahtar yok — kesim net hata verir`}
            onClick={() => issue(chosen.map(row => row.id))}>
            <Send size={14} aria-hidden="true" />
            <span>E-Arşiv Kes ({chosen.length}) · {providerLabel}</span>
          </CButton>
        )}
        columns={columns}
        rows={visibleRows}
        rowKey={row => row.id}
        emptyText="Kayıt yok."
        rowActions={row => {
          if (row.isInvoiced) {
            return [
              ...(row.pdfUrl
                ? [{ key: 'pdf', label: 'PDF Görüntüle', icon: <FileText size={14} aria-hidden="true" />, onClick: () => window.open(row.pdfUrl ?? '', '_blank', 'noopener,noreferrer') }]
                : []),
              {
                key: 'cancel',
                label: 'Faturayı İptal Et',
                icon: <Ban size={14} aria-hidden="true" />,
                danger: true,
                onClick: () => { setFormError(''); setCancelReason(''); setCancelling(row); },
              },
            ];
          }
          if (row.error) {
            return [
              { key: 'error', label: 'Hatayı Gör', icon: <AlertTriangle size={14} aria-hidden="true" />, onClick: () => setErrorRow(row) },
              { key: 'retry', label: 'Yeniden Dene', icon: <RotateCw size={14} aria-hidden="true" />, onClick: () => issue([row.id]) },
            ];
          }
          return [{ key: 'issue', label: 'E-Arşiv Kes', icon: <Send size={14} aria-hidden="true" />, onClick: () => issue([row.id]) }];
        }}
      />

      <ErpQuickModal
        visible={cancelling !== null}
        title="Faturayı İptal Et"
        subtitle={cancelling ? `${cancelling.documentNo} · ${cancelling.invoiceNo ?? ''}` : undefined}
        onClose={() => setCancelling(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setCancelling(null)}>Vazgeç</CButton>
            <CButton id="earchive-cancel-confirm" type="button" size="sm" color="danger" disabled={saving} onClick={() => void cancel()}>
              <Ban size={14} className="me-1" aria-hidden="true" />
              İptal Et
            </CButton>
          </>
        )}
      >
        <div className="d-flex flex-column gap-2">
          <p className="small mb-0">
            Fatura sağlayıcıda iptal edilir ve geri alınamaz. Belge havuza döner ve yeniden faturalanabilir.
            Faturası kesilmiş iadesi olan satışta önce iade faturası iptal edilmelidir.
          </p>
          {formError && <div className="text-danger small">{formError}</div>}
          <div>
            <CFormLabel htmlFor="earchive-cancel-reason">İptal nedeni</CFormLabel>
            <CFormInput id="earchive-cancel-reason" size="sm" maxLength={200} value={cancelReason} onChange={event => setCancelReason(event.target.value)} />
          </div>
        </div>
      </ErpQuickModal>

      <ErpQuickModal
        visible={errorRow !== null}
        title="Kesim Hatası"
        subtitle={errorRow ? `${errorRow.documentNo} · ${errorRow.customerName}` : undefined}
        onClose={() => setErrorRow(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setErrorRow(null)}>Kapat</CButton>
            <CButton
              id="earchive-retry"
              type="button"
              size="sm"
              color="primary"
              disabled={issuing}
              onClick={() => {
                const id = errorRow?.id;
                setErrorRow(null);
                if (id !== undefined) void issue([id]);
              }}
            >
              <RotateCw size={14} className="me-1" aria-hidden="true" />
              Yeniden Dene
            </CButton>
          </>
        )}
      >
        <div className="d-flex flex-column gap-2 small">
          <p className="mb-0">{errorRow?.error}</p>
          {errorRow?.errorAt && <p className="mb-0 text-body-secondary">Son deneme: {new Date(errorRow.errorAt).toLocaleString('tr-TR')}</p>}
        </div>
      </ErpQuickModal>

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
          {' '}Tüm alanlar zorunludur. Sağlayıcının gerçek API sözleşmesi henüz doğrulanmadı.
        </p>
        <div>
          <CFormLabel htmlFor="earchive-cred-provider">Sağlayıcı</CFormLabel>
          <CFormSelect id="earchive-cred-provider" size="sm" value={credProvider} onChange={event => setCredProvider(event.target.value as EArchiveProvider)}>
            {providers.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </CFormSelect>
        </div>
        <div>
          <CFormLabel htmlFor="earchive-cred-url">Base URL</CFormLabel>
          <CFormInput id="earchive-cred-url" size="sm" type="url" required pattern="https://.*" maxLength={300} placeholder="https://..." value={credDraft.baseUrl} onChange={event => setCredDraft(current => ({ ...current, baseUrl: event.target.value }))} />
        </div>
        <div>
          <CFormLabel htmlFor="earchive-cred-key">API key</CFormLabel>
          <CFormInput id="earchive-cred-key" size="sm" required maxLength={200} value={credDraft.apiKey} onChange={event => setCredDraft(current => ({ ...current, apiKey: event.target.value }))} />
        </div>
        <div>
          <CFormLabel htmlFor="earchive-cred-secret">API secret</CFormLabel>
          <CFormInput id="earchive-cred-secret" size="sm" type="password" required maxLength={200} autoComplete="new-password" value={credDraft.apiSecret} onChange={event => setCredDraft(current => ({ ...current, apiSecret: event.target.value }))} />
        </div>
        <div>
          <CFormLabel htmlFor="earchive-cred-company">Firma / satıcı no</CFormLabel>
          <CFormInput id="earchive-cred-company" size="sm" required maxLength={80} value={credDraft.companyOrSupplierId} onChange={event => setCredDraft(current => ({ ...current, companyOrSupplierId: event.target.value }))} />
        </div>
      </ErpFormDrawer>
    </>
  );
}
