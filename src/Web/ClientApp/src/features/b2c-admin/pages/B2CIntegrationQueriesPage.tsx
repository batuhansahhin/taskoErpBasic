import { useMemo, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardHeader,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CFormTextarea,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { DatabaseZap, Play, Send } from 'lucide-react';
import { ErpPageHeader } from '../../../shared/components/coreui';
import { errorText } from '../../../shared/api/httpClient';
import {
  previewB2CIntegrationQuery,
  testB2CSyncProducts,
  type B2CIntegrationQueryPreview,
  type B2CPreviewTable,
} from '../api/b2cAdminApi';

const tables: { id: B2CPreviewTable; title: string }[] = [
  { id: 'listings', title: 'Vitrin listingleri' },
  { id: 'categories', title: 'Vitrin kategori ayarları' },
  { id: 'config', title: 'Entegrasyon ayarları' },
  { id: 'logs', title: 'Son entegrasyon logları' },
];

const sampleSyncBody = `{
  "items": [
    {
      "sku": "KUP-0001",
      "barcode": "8690000001101",
      "b2CPrice": 149.9,
      "isPublished": true,
      "displayOrder": 10,
      "customTitle": "API Test Ürün"
    }
  ]
}`;

export function B2CIntegrationQueriesPage() {
  const [table, setTable] = useState<B2CPreviewTable>('listings');
  const [search, setSearch] = useState('');
  const [preview, setPreview] = useState<B2CIntegrationQueryPreview | null>(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [apiKey, setApiKey] = useState('');
  const [apiBody, setApiBody] = useState(sampleSyncBody);
  const [apiResponse, setApiResponse] = useState('');

  const columnCount = useMemo(() => preview?.columns.length ?? 0, [preview]);

  const runPreview = async () => {
    setError('');
    setMessage('');
    try {
      const result = await previewB2CIntegrationQuery(table, search.trim());
      setPreview(result);
      setMessage(`${result.rowCount} satır önizlendi.`);
    } catch (reason) {
      setPreview(null);
      setError(errorText(reason));
    }
  };

  const runApiTest = async () => {
    setError('');
    setMessage('');
    setApiResponse('');
    try {
      const key = apiKey.trim();
      if (!key) {
        setError('API anahtarını girin. Anahtar yalnızca Entegrasyon sayfasında oluşturulurken bir kez gösterilir.');
        return;
      }
      const response = await testB2CSyncProducts(key, apiBody);
      setApiResponse(`${response.status} ${response.statusText}
${response.body}`);
      setMessage(response.status < 400 ? 'API çağrısı tamamlandı.' : 'API çağrısı hata döndü.');
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader
        icon={<DatabaseZap size={20} strokeWidth={2.1} />}
        title="Entegrasyon Sorguları"
        subtitle="B2C tabloları için salt-okunur önizleme (en fazla 100 satır) ve canlı API test konsolu"
      />
      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <CCardHeader className="bg-transparent">
          <h3 className="h6 fw-bold mb-0">Tablo Önizleme</h3>
        </CCardHeader>
        <CCardBody className="d-flex flex-column gap-3">
          <CRow className="g-3 align-items-end">
            <CCol md={5}>
              <CFormLabel htmlFor="query-table">Tablo</CFormLabel>
              <CFormSelect id="query-table" size="sm" value={table} onChange={event => setTable(event.target.value as B2CPreviewTable)}>
                {tables.map(item => <option key={item.id} value={item.id}>{item.title}</option>)}
              </CFormSelect>
            </CCol>
            <CCol md={5}>
              <CFormLabel htmlFor="query-search">Ara</CFormLabel>
              <CFormInput id="query-search" size="sm" value={search} maxLength={100} onChange={event => setSearch(event.target.value)} />
            </CCol>
            <CCol md={2}>
              <CButton id="query-preview" type="button" size="sm" color="primary" className="w-100" onClick={runPreview}>
                <Play size={14} aria-hidden="true" />
                <span>Önizle</span>
              </CButton>
            </CCol>
          </CRow>
          {preview && (
            <div className="table-responsive" style={{ maxHeight: 420 }}>
              <CTable small hover className="tasko-cui-table mb-0">
                <CTableHead>
                  <CTableRow>{preview.columns.map(column => <CTableHeaderCell key={column}>{column}</CTableHeaderCell>)}</CTableRow>
                </CTableHead>
                <CTableBody>
                  {preview.rows.length === 0 && (
                    <CTableRow><CTableDataCell colSpan={Math.max(columnCount, 1)} className="text-body-secondary">Satır yok.</CTableDataCell></CTableRow>
                  )}
                  {preview.rows.map((row, index) => (
                    <CTableRow key={index}>
                      {row.map((cell, cellIndex) => (
                        <CTableDataCell key={cellIndex} className="small">{cell == null ? '' : String(cell)}</CTableDataCell>
                      ))}
                    </CTableRow>
                  ))}
                </CTableBody>
              </CTable>
            </div>
          )}
        </CCardBody>
      </CCard>

      <CCard className="tasko-cui-card">
        <CCardHeader className="bg-transparent">
          <h3 className="h6 fw-bold mb-0">Canlı API Test Konsolu</h3>
          <small className="text-body-secondary font-monospace">POST /api/b2c-integration/sync-products · header: X-B2C-Api-Key</small>
        </CCardHeader>
        <CCardBody className="d-flex flex-column gap-3">
          <div style={{ maxWidth: 420 }}>
            <CFormLabel htmlFor="query-api-key">API anahtarı</CFormLabel>
            <CFormInput id="query-api-key" size="sm" type="password" autoComplete="off" value={apiKey} onChange={event => setApiKey(event.target.value)} />
          </div>
          <div>
            <CFormLabel htmlFor="query-api-body">İstek gövdesi (JSON)</CFormLabel>
            <CFormTextarea id="query-api-body" rows={10} className="font-monospace small" value={apiBody} onChange={event => setApiBody(event.target.value)} />
          </div>
          <div className="d-flex justify-content-end">
            <CButton id="query-api-send" type="button" size="sm" color="primary" onClick={runApiTest}>
              <Send size={14} aria-hidden="true" />
              <span>Gönder</span>
            </CButton>
          </div>
          {apiResponse && <pre className="bg-body-tertiary p-3 rounded small mb-0"><code>{apiResponse}</code></pre>}
        </CCardBody>
      </CCard>
    </div>
  );
}
