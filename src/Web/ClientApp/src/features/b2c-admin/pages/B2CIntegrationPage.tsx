import { useEffect, useState } from 'react';
import {
  CAlert,
  CBadge,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCardHeader,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSwitch,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Copy, KeyRound, ListChecks, Plug } from 'lucide-react';
import { ErpPageHeader, ErpQuickModal, ErpStatusBadge } from '../../../shared/components/coreui';
import { errorText } from '../../../shared/api/httpClient';
import {
  getB2CIntegration,
  getB2CIntegrationSchema,
  listB2CIntegrationLogs,
  saveB2CIntegration,
  type B2CIntegration,
  type B2CIntegrationLog,
  type B2CIntegrationSchema,
} from '../api/b2cAdminApi';

export function B2CIntegrationPage() {
  const [config, setConfig] = useState<B2CIntegration | null>(null);
  const [logs, setLogs] = useState<B2CIntegrationLog[]>([]);
  const [schema, setSchema] = useState<B2CIntegrationSchema | null>(null);
  const [webhookUrl, setWebhookUrl] = useState('');
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [logsOpen, setLogsOpen] = useState(false);

  const load = async () => {
    const [integration, logRows, schemaInfo] = await Promise.all([
      getB2CIntegration(),
      listB2CIntegrationLogs(),
      getB2CIntegrationSchema(),
    ]);
    setConfig(integration);
    setWebhookUrl(integration.webhookUrl || '');
    setLogs(logRows);
    setSchema(schemaInfo);
  };

  useEffect(() => {
    load().catch(reason => setError(errorText(reason)));
  }, []);

  const persist = async (rotateApiKey = false) => {
    if (!config) return;
    setError('');
    setMessage('');
    try {
      const saved = await saveB2CIntegration({
        isStorefrontActive: config.isStorefrontActive,
        webhookUrl,
        autoSyncNewProducts: config.autoSyncNewProducts,
        syncIntervalMinutes: config.syncIntervalMinutes,
        rotateApiKey,
      });
      setConfig(saved);
      setMessage(rotateApiKey ? 'Yeni API anahtarı oluşturuldu.' : 'Entegrasyon ayarları kaydedildi.');
      setLogs(await listB2CIntegrationLogs());
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const copy = async (value: string) => {
    await navigator.clipboard.writeText(value);
    setMessage('Panoya kopyalandı.');
  };

  const header = (
    <ErpPageHeader
      icon={<Plug size={20} strokeWidth={2.1} />}
      title="B2C Entegrasyon"
      subtitle="Vitrin verileri çekirdek ERP'den izole tablolarda tutulur; API anahtarı ve otomasyon kuralları"
      actions={(
        <CButton id="b2c-integration-logs-open" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setLogsOpen(true)}>
          <ListChecks size={14} aria-hidden="true" />
          <span>İşlem Logları</span>
        </CButton>
      )}
    />
  );

  if (!config) {
    return (
      <div className="d-flex flex-column gap-3">
        {header}
        {error ? <CAlert color="danger" className="mb-0">{error}</CAlert> : <p className="text-body-secondary">Yükleniyor…</p>}
      </div>
    );
  }

  const copyButton = (value: string, disabled = false) => (
    <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={disabled} onClick={() => copy(value)}>
      <Copy size={14} aria-hidden="true" />
      <span>Kopyala</span>
    </CButton>
  );

  return (
    <div className="d-flex flex-column gap-3">
      {header}
      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      <form id="b2c-integration-form" onSubmit={event => { event.preventDefault(); persist(false); }}>
        <CCard className="tasko-cui-card">
          <CCardHeader className="bg-transparent">
            <h3 className="h6 fw-bold mb-0">Vitrin ve Otomasyon</h3>
          </CCardHeader>
          <CCardBody className="d-flex flex-column gap-3">
            <div className="d-flex flex-wrap align-items-center gap-3">
              <CFormSwitch
                id="b2c-storefront-active"
                label="Vitrin aktif (kapalıysa bakım / boş vitrin)"
                checked={config.isStorefrontActive}
                onChange={event => setConfig({ ...config, isStorefrontActive: event.target.checked })}
              />
              <span className="d-inline-flex flex-wrap gap-2 small">
                <CBadge color="secondary" className="fw-normal">Listing {config.listingCount}</CBadge>
                <CBadge color="secondary" className="fw-normal">Yayında {config.publishedCount}</CBadge>
                <CBadge color="secondary" className="fw-normal">Kategori ayarı {config.categorySettingCount}</CBadge>
              </span>
            </div>
            <CRow className="g-3">
              <CCol md={8}>
                <CFormLabel htmlFor="b2c-webhook">Webhook URL</CFormLabel>
                <CFormInput id="b2c-webhook" size="sm" value={webhookUrl} placeholder="https://..." onChange={event => setWebhookUrl(event.target.value)} />
              </CCol>
              <CCol md={4}>
                <CFormLabel htmlFor="b2c-sync-interval">Senkron aralığı (dk)</CFormLabel>
                <CFormInput
                  id="b2c-sync-interval"
                  size="sm"
                  type="number"
                  min={5}
                  max={1440}
                  value={config.syncIntervalMinutes}
                  onChange={event => setConfig({ ...config, syncIntervalMinutes: Number(event.target.value || 60) })}
                />
              </CCol>
            </CRow>
            <CFormSwitch
              id="b2c-auto-sync"
              label="Yeni ürünleri otomatik listing'e ekle"
              checked={config.autoSyncNewProducts}
              onChange={event => setConfig({ ...config, autoSyncNewProducts: event.target.checked })}
            />
          </CCardBody>
          <CCardFooter className="bg-transparent d-flex justify-content-end px-4 py-3">
            <CButton id="b2c-integration-save" type="submit" size="sm" color="primary">Kaydet</CButton>
          </CCardFooter>
        </CCard>
      </form>

      <CCard className="tasko-cui-card">
        <CCardHeader className="bg-transparent">
          <h3 className="h6 fw-bold mb-0">API Anahtarı</h3>
        </CCardHeader>
        <CCardBody className="d-flex flex-column gap-2">
          <div className="d-flex flex-wrap align-items-center gap-2">
            <code id="b2c-api-key" className="bg-body-tertiary px-2 py-1 rounded">{config.apiKey || config.apiKeyMasked || 'Henüz oluşturulmadı'}</code>
            {copyButton(config.apiKey ?? '', !config.apiKey)}
            <CButton id="b2c-api-key-rotate" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => persist(true)}>
              <KeyRound size={14} aria-hidden="true" />
              <span>Oluştur / Yenile</span>
            </CButton>
          </div>
          {config.apiKey && (
            <CAlert color="warning" className="mb-0 py-2 small">Bu anahtar yalnızca şimdi gösteriliyor; kopyalayıp güvenli bir yerde saklayın.</CAlert>
          )}
          <small className="text-body-secondary">Dış çağrılarda X-B2C-Api-Key header'ı kullanın. Kayıtlı anahtar yalnızca maskeli görünür; kaybedilirse yenileyin.</small>
        </CCardBody>
      </CCard>

      {schema && (
        <CCard className="tasko-cui-card">
          <CCardHeader className="bg-transparent">
            <h3 className="h6 fw-bold mb-0">Veritabanı ve API Müdahale Rehberi</h3>
          </CCardHeader>
          <CCardBody className="d-flex flex-column gap-3">
            <CTable small className="tasko-cui-table mb-0">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Tablo</CTableHeaderCell>
                  <CTableHeaderCell>Kolonlar</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {schema.tables.map(table => (
                  <CTableRow key={table.tableName}>
                    <CTableDataCell><code>{table.tableName}</code></CTableDataCell>
                    <CTableDataCell className="small">{table.columns.join(', ')}</CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
            {[{ title: 'Örnek SQL', items: schema.sampleSql }, { title: 'Örnek API', items: schema.sampleApi }].map(group => (
              <div key={group.title} className="d-flex flex-column gap-2">
                <h4 className="h6 mb-0">{group.title}</h4>
                {group.items.map(sample => (
                  <div key={sample} className="d-flex align-items-start gap-2">
                    <pre className="bg-body-tertiary p-2 rounded small mb-0 flex-grow-1"><code>{sample}</code></pre>
                    {copyButton(sample)}
                  </div>
                ))}
              </div>
            ))}
          </CCardBody>
        </CCard>
      )}

      <ErpQuickModal
        visible={logsOpen}
        size="xl"
        title="Entegrasyon İşlem Logları"
        onClose={() => setLogsOpen(false)}
        footer={<CButton type="button" size="sm" color="primary" onClick={() => setLogsOpen(false)}>Kapat</CButton>}
      >
        <div className="table-responsive" style={{ maxHeight: 460 }}>
          <CTable id="b2c-integration-logs" small hover className="tasko-cui-table mb-0">
            <CTableHead>
              <CTableRow>
                <CTableHeaderCell>Zaman</CTableHeaderCell>
                <CTableHeaderCell>Kaynak</CTableHeaderCell>
                <CTableHeaderCell>İşlem</CTableHeaderCell>
                <CTableHeaderCell className="text-end">Kayıt</CTableHeaderCell>
                <CTableHeaderCell>Sonuç</CTableHeaderCell>
                <CTableHeaderCell>Detay</CTableHeaderCell>
              </CTableRow>
            </CTableHead>
            <CTableBody>
              {logs.length === 0 && (
                <CTableRow><CTableDataCell colSpan={6} className="text-body-secondary">Log yok.</CTableDataCell></CTableRow>
              )}
              {logs.map(log => (
                <CTableRow key={log.id}>
                  <CTableDataCell className="text-nowrap">{new Date(log.createdAt).toLocaleString('tr-TR')}</CTableDataCell>
                  <CTableDataCell>{log.source}</CTableDataCell>
                  <CTableDataCell>{log.operation}</CTableDataCell>
                  <CTableDataCell className="text-end">{log.affectedRecords}</CTableDataCell>
                  <CTableDataCell><ErpStatusBadge tone={log.isSuccess ? 'success' : 'danger'} label={log.isSuccess ? 'OK' : 'Hata'} /></CTableDataCell>
                  <CTableDataCell className="small">{log.detail}</CTableDataCell>
                </CTableRow>
              ))}
            </CTableBody>
          </CTable>
        </div>
      </ErpQuickModal>
    </div>
  );
}
