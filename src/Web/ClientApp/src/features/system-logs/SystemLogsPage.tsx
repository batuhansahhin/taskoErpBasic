import { type ReactNode, useCallback, useEffect, useState } from 'react';
import { CBadge, CFormInput, CFormLabel, CFormSelect, CSpinner, CTable, CTableBody, CTableDataCell, CTableHead, CTableHeaderCell, CTableRow } from '@coreui/react';
import { AlertTriangle, Eye, History, OctagonAlert } from 'lucide-react';
import { errorText } from '../../shared/api/httpClient';
import { ErpListView, ErpQuickModal, ErpTabbedPage, type ErpActiveFilterChip, type ErpListColumn } from '../../shared/components/coreui';
import {
  type AuditOperation,
  type AuditOperationDetail,
  type AuditOperationPage,
  type SystemLogItem,
  type SystemLogLevel,
  type SystemLogPage,
  getAuditOperation,
  getSystemLogs,
  listAuditOperations,
} from './api/systemLogsApi';

const PAGE_SIZE = 25;

const moduleLabels: Record<string, string> = {
  inventory: 'Stok',
  parties: 'Cari',
  finance: 'Finans',
  sales: 'Satış',
  marketplace: 'Pazaryeri',
  storefront: 'Vitrin',
  company: 'Firma',
  staff: 'Personel',
  auth: 'Oturum',
  export: 'Dışa Aktarım',
  other: 'Diğer',
};

const actionLabels: Record<string, string> = {
  create: 'Oluşturma',
  update: 'Değişiklik',
  delete: 'Silme',
  login: 'Giriş',
  login_failed: 'Hatalı Giriş',
  logout: 'Çıkış',
  export: 'Dışa Aktarım',
  mixed: 'Karma',
};

const actionTones: Record<string, string> = {
  create: 'success',
  update: 'info',
  delete: 'danger',
  login_failed: 'warning',
};

/** Kayıt zamanı Türkiye saatiyle gösterilir. */
function turkeyTime(value: string) {
  return new Date(value).toLocaleString('tr-TR', { timeZone: 'Europe/Istanbul' });
}

function useDebounced(value: string, delay = 350) {
  const [debounced, setDebounced] = useState(value);
  useEffect(() => {
    const timer = window.setTimeout(() => setDebounced(value), delay);
    return () => window.clearTimeout(timer);
  }, [value, delay]);
  return debounced;
}

function DateRange({ idPrefix, from, to, onFrom, onTo }: { idPrefix: string; from: string; to: string; onFrom: (value: string) => void; onTo: (value: string) => void }) {
  return (
    <div className="row g-2">
      <div className="col-6">
        <CFormLabel htmlFor={`${idPrefix}-from`}>Başlangıç</CFormLabel>
        <CFormInput id={`${idPrefix}-from`} size="sm" type="date" value={from} onChange={event => onFrom(event.target.value)} />
      </div>
      <div className="col-6">
        <CFormLabel htmlFor={`${idPrefix}-to`}>Bitiş</CFormLabel>
        <CFormInput id={`${idPrefix}-to`} size="sm" type="date" value={to} onChange={event => onTo(event.target.value)} />
      </div>
    </div>
  );
}

function dateChips(from: string, to: string, setFrom: (value: string) => void, setTo: (value: string) => void): ErpActiveFilterChip[] {
  return [
    ...(from ? [{ key: 'from', label: `Başlangıç: ${from}`, onRemove: () => setFrom('') }] : []),
    ...(to ? [{ key: 'to', label: `Bitiş: ${to}`, onRemove: () => setTo('') }] : []),
  ];
}

function ChangeValue({ value, masked }: { value: string | null; masked: boolean }) {
  if (masked) return <span className="text-body-secondary">•••• (gizli)</span>;
  if (value === null || value === '') return <span className="text-body-secondary">—</span>;
  return <span className="text-break">{value}</span>;
}

function AuditTab() {
  const [search, setSearch] = useState('');
  const [module, setModule] = useState('');
  const [action, setAction] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [data, setData] = useState<AuditOperationPage | null>(null);
  const [error, setError] = useState('');
  const [detail, setDetail] = useState<AuditOperationDetail | null>(null);
  const [opening, setOpening] = useState('');
  const term = useDebounced(search);

  const load = useCallback((page: number) => {
    setError('');
    listAuditOperations({ search: term.trim(), module, action, dateFrom: from, dateTo: to, page, pageSize: PAGE_SIZE })
      .then(setData)
      .catch(reason => setError(errorText(reason)));
  }, [term, module, action, from, to]);

  useEffect(() => { load(1); }, [load]);

  const open = (row: AuditOperation) => {
    setOpening(row.correlationId);
    getAuditOperation(row.correlationId)
      .then(setDetail)
      .catch(reason => setError(errorText(reason)))
      .finally(() => setOpening(''));
  };

  const columns: ErpListColumn<AuditOperation>[] = [
    { key: 'time', label: 'Zaman', locked: true, render: row => turkeyTime(row.createdAt), exportValue: row => turkeyTime(row.createdAt) },
    { key: 'actor', label: 'Kullanıcı', render: row => row.actorName },
    {
      key: 'action',
      label: 'İşlem',
      render: row => <CBadge color={actionTones[row.action] ?? 'secondary'}>{actionLabels[row.action] ?? row.action}</CBadge>,
      exportValue: row => actionLabels[row.action] ?? row.action,
    },
    { key: 'module', label: 'Modül', render: row => row.modules.map(item => moduleLabels[item] ?? item).join(', ') },
    { key: 'summary', label: 'Kayıt', render: row => row.summary },
    { key: 'count', label: 'Satır', align: 'end', render: row => row.entryCount },
    { key: 'ip', label: 'IP', defaultHidden: true, render: row => row.ipAddress ?? '—' },
    { key: 'path', label: 'Adres', defaultHidden: true, render: row => row.requestPath ?? '—' },
  ];

  const chips: ErpActiveFilterChip[] = [
    ...(module ? [{ key: 'module', label: `Modül: ${moduleLabels[module] ?? module}`, onRemove: () => setModule('') }] : []),
    ...(action ? [{ key: 'action', label: `İşlem: ${actionLabels[action] ?? action}`, onRemove: () => setAction('') }] : []),
    ...dateChips(from, to, setFrom, setTo),
  ];

  return (
    <>
      <ErpListView
        storageKey="systemAuditLogs"
        tableId="system-audit-table"
        searchId="system-audit-search"
        icon={<History size={20} strokeWidth={2.1} />}
        title="İşlem Geçmişi"
        subtitle="Kim, ne zaman, hangi kaydı değiştirdi; giriş, çıkış ve dışa aktarımlar (180 gün saklanır)"
        error={error}
        searchValue={search}
        searchPlaceholder="Kayıt, tür veya kullanıcı ara..."
        onSearchChange={setSearch}
        drawerFilters={(
          <>
            <div>
              <CFormLabel htmlFor="audit-module">Modül</CFormLabel>
              <CFormSelect id="audit-module" size="sm" value={module} onChange={event => setModule(event.target.value)}>
                <option value="">Tümü</option>
                {Object.entries(moduleLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </CFormSelect>
            </div>
            <div>
              <CFormLabel htmlFor="audit-action">İşlem</CFormLabel>
              <CFormSelect id="audit-action" size="sm" value={action} onChange={event => setAction(event.target.value)}>
                <option value="">Tümü</option>
                {Object.entries(actionLabels).filter(([value]) => value !== 'mixed').map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </CFormSelect>
            </div>
            <DateRange idPrefix="audit" from={from} to={to} onFrom={setFrom} onTo={setTo} />
          </>
        )}
        activeFilters={chips}
        onResetFilters={() => { setModule(''); setAction(''); setFrom(''); setTo(''); }}
        columns={columns}
        rows={data?.items ?? []}
        rowKey={row => row.correlationId}
        emptyText="İşlem kaydı yok."
        serverPaging={data ? { page: data.page, pageSize: data.pageSize, totalCount: data.totalCount, onPageChange: load } : undefined}
        rowActions={row => [{
          key: 'detail',
          label: opening === row.correlationId ? 'Açılıyor...' : 'Değişiklikleri İncele',
          icon: <Eye size={14} aria-hidden="true" />,
          disabled: opening === row.correlationId,
          onClick: () => open(row),
        }]}
      />
      <ErpQuickModal
        visible={detail !== null}
        size="xl"
        title={detail ? detail.operation.summary : ''}
        subtitle={detail ? `${turkeyTime(detail.operation.createdAt)} · ${detail.operation.actorName}${detail.operation.ipAddress ? ` · ${detail.operation.ipAddress}` : ''}` : undefined}
        onClose={() => setDetail(null)}
      >
        {detail && (
          <div className="d-flex flex-column gap-3" id="audit-detail">
            {detail.truncated && <small className="text-warning-emphasis">İşlemde 500'den fazla satır var; ilk 500 satır gösteriliyor.</small>}
            {detail.entries.map(entry => (
              <div key={entry.id}>
                <div className="d-flex align-items-center gap-2 mb-1">
                  <CBadge color={actionTones[entry.action] ?? 'secondary'}>{actionLabels[entry.action] ?? entry.action}</CBadge>
                  <strong>{entry.entityType}</strong>
                  {entry.entityLabel && <span>{entry.entityLabel}</span>}
                  {entry.entityId && <small className="text-body-secondary">#{entry.entityId}</small>}
                </div>
                {entry.changes.length === 0 ? (
                  <small className="text-body-secondary">Alan değişikliği yok.</small>
                ) : (
                  <CTable small bordered responsive className="mb-0">
                    <CTableHead>
                      <CTableRow>
                        <CTableHeaderCell style={{ width: '25%' }}>Alan</CTableHeaderCell>
                        <CTableHeaderCell>Önce</CTableHeaderCell>
                        <CTableHeaderCell>Sonra</CTableHeaderCell>
                      </CTableRow>
                    </CTableHead>
                    <CTableBody>
                      {entry.changes.map(change => (
                        <CTableRow key={change.field}>
                          <CTableDataCell>{change.label}</CTableDataCell>
                          <CTableDataCell><ChangeValue value={change.old} masked={change.masked} /></CTableDataCell>
                          <CTableDataCell><ChangeValue value={change.new} masked={change.masked} /></CTableDataCell>
                        </CTableRow>
                      ))}
                    </CTableBody>
                  </CTable>
                )}
              </div>
            ))}
          </div>
        )}
      </ErpQuickModal>
    </>
  );
}

function LogTab({ level }: { level: SystemLogLevel }) {
  const [search, setSearch] = useState('');
  const [source, setSource] = useState('');
  const [statusCode, setStatusCode] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [data, setData] = useState<SystemLogPage | null>(null);
  const [error, setError] = useState('');
  const [detail, setDetail] = useState<SystemLogItem | null>(null);
  const term = useDebounced(search);
  const isError = level === 'Error';

  const load = useCallback((page: number) => {
    setError('');
    getSystemLogs({ level, search: term.trim(), source, statusCode, dateFrom: from, dateTo: to, page, pageSize: PAGE_SIZE })
      .then(setData)
      .catch(reason => setError(errorText(reason)));
  }, [level, term, source, statusCode, from, to]);

  useEffect(() => { load(1); }, [load]);

  const columns: ErpListColumn<SystemLogItem>[] = [
    { key: 'time', label: 'Zaman', locked: true, render: row => turkeyTime(row.createdAt), exportValue: row => turkeyTime(row.createdAt) },
    { key: 'message', label: 'Mesaj', render: row => <span className="text-break">{row.message}</span> },
    { key: 'status', label: 'Kod', render: row => row.statusCode ?? '—' },
    { key: 'source', label: 'Kaynak', render: row => row.source ?? '—' },
    { key: 'path', label: 'Adres', render: row => row.requestPath ?? '—' },
    { key: 'user', label: 'Kullanıcı', render: row => row.userName ?? row.userId ?? '—' },
  ];

  const chips: ErpActiveFilterChip[] = [
    ...(source ? [{ key: 'source', label: `Kaynak: ${source}`, onRemove: () => setSource('') }] : []),
    ...(statusCode ? [{ key: 'status', label: `Kod: ${statusCode}`, onRemove: () => setStatusCode('') }] : []),
    ...dateChips(from, to, setFrom, setTo),
  ];

  let body: ReactNode = null;
  if (detail) {
    body = (
      <div className="d-flex flex-column gap-2" id="system-log-detail">
        <div className="text-break"><strong>{detail.message}</strong></div>
        <small className="text-body-secondary">
          {[detail.source, detail.statusCode ? `HTTP ${detail.statusCode}` : null, detail.requestPath, detail.userName ?? detail.userId].filter(Boolean).join(' · ')}
        </small>
        {detail.exception
          ? <pre className="small bg-body-tertiary p-2 rounded mb-0" style={{ maxHeight: '55vh', overflow: 'auto', whiteSpace: 'pre-wrap' }}>{detail.exception}</pre>
          : <small className="text-body-secondary">Ek ayrıntı yok.</small>}
      </div>
    );
  }

  return (
    <>
      <ErpListView
        storageKey={isError ? 'systemErrorLogs' : 'systemWarningLogs'}
        tableId={isError ? 'system-error-table' : 'system-warning-table'}
        searchId={isError ? 'system-error-search' : 'system-warning-search'}
        icon={isError ? <OctagonAlert size={20} strokeWidth={2.1} /> : <AlertTriangle size={20} strokeWidth={2.1} />}
        title={isError ? 'Hatalar' : 'Uyarılar'}
        subtitle={isError
          ? 'Beklenmeyen sunucu hataları ve tam dökümleri (14 gün saklanır)'
          : 'Doğrulama, yetki, bulunamadı ve iş kuralı yanıtları (14 gün saklanır)'}
        error={error}
        searchValue={search}
        searchPlaceholder="Mesaj, adres veya kaynak ara..."
        onSearchChange={setSearch}
        drawerFilters={(
          <>
            <div>
              <CFormLabel htmlFor={`${level}-source`}>Kaynak</CFormLabel>
              <CFormSelect id={`${level}-source`} size="sm" value={source} onChange={event => setSource(event.target.value)}>
                <option value="">Tümü</option>
                {(data?.sources ?? []).map(value => <option key={value} value={value}>{value}</option>)}
              </CFormSelect>
            </div>
            <div>
              <CFormLabel htmlFor={`${level}-status`}>Durum kodu</CFormLabel>
              <CFormSelect id={`${level}-status`} size="sm" value={statusCode} onChange={event => setStatusCode(event.target.value)}>
                <option value="">Tümü</option>
                {(data?.statusCodes ?? []).map(value => <option key={value} value={value}>{value}</option>)}
              </CFormSelect>
            </div>
            <DateRange idPrefix={level} from={from} to={to} onFrom={setFrom} onTo={setTo} />
          </>
        )}
        activeFilters={chips}
        onResetFilters={() => { setSource(''); setStatusCode(''); setFrom(''); setTo(''); }}
        columns={columns}
        rows={data?.items ?? []}
        rowKey={row => row.id}
        emptyText={isError ? 'Hata kaydı yok.' : 'Uyarı kaydı yok.'}
        serverPaging={data ? { page: data.page, pageSize: data.pageSize, totalCount: data.totalCount, onPageChange: load } : undefined}
        rowActions={row => [{ key: 'detail', label: 'Ayrıntıyı Göster', icon: <Eye size={14} aria-hidden="true" />, onClick: () => setDetail(row) }]}
      />
      <ErpQuickModal visible={detail !== null} size="xl" title={isError ? 'Hata Ayrıntısı' : 'Uyarı Ayrıntısı'} subtitle={detail ? turkeyTime(detail.createdAt) : undefined} onClose={() => setDetail(null)}>
        {body ?? <CSpinner size="sm" />}
      </ErpQuickModal>
    </>
  );
}

/** Sistem Kayıtları (yalnız Yönetici): işlem geçmişi, hatalar ve uyarılar. */
export function SystemLogsPage() {
  return (
    <ErpTabbedPage
      label="Sistem kaydı sekmeleri"
      tabs={[
        { id: 'islem', title: 'İşlem Geçmişi', content: <AuditTab /> },
        { id: 'hatalar', title: 'Hatalar', content: <LogTab level="Error" /> },
        { id: 'uyarilar', title: 'Uyarılar', content: <LogTab level="Warning" /> },
      ]}
    />
  );
}
