import { useMemo, useState } from 'react';
import { errorText } from '../../../shared/api/httpClient';
import {
  getB2CIntegration,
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

  const loadKey = async () => {
    try {
      const integration = await getB2CIntegration();
      setApiKey(integration.apiKey || '');
      if (!integration.apiKey) setMessage('Önce Entegrasyon sayfasından API anahtarı oluşturun.');
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const runApiTest = async () => {
    setError('');
    setMessage('');
    setApiResponse('');
    try {
      let key = apiKey;
      if (!key) {
        const integration = await getB2CIntegration();
        key = integration.apiKey || '';
        setApiKey(key);
      }
      if (!key) {
        setError('API anahtarı yok. Entegrasyon sayfasından oluşturun.');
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
    <div className="b2c-integration-queries">
      <h2>Entegrasyon Sorguları</h2>
      <p>İzole B2C tabloları için salt-okunur önizleme (en fazla 100 satır) ve canlı API test konsolu.</p>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}

      <section>
        <h3>Tablo önizleme</h3>
        <label>
          Tablo
          <select value={table} onChange={event => setTable(event.target.value as B2CPreviewTable)}>
            {tables.map(item => <option key={item.id} value={item.id}>{item.title}</option>)}
          </select>
        </label>
        <label>
          Ara
          <input value={search} maxLength={100} onChange={event => setSearch(event.target.value)} />
        </label>
        <div className="b2c-catalog-actions">
          <button type="button" onClick={runPreview}>Önizle</button>
        </div>
        {preview && (
          <div className="table-scroll">
            <table>
              <thead>
                <tr>{preview.columns.map(column => <th key={column}>{column}</th>)}</tr>
              </thead>
              <tbody>
                {preview.rows.length === 0 && (
                  <tr><td colSpan={Math.max(columnCount, 1)}>Satır yok.</td></tr>
                )}
                {preview.rows.map((row, index) => (
                  <tr key={index}>
                    {row.map((cell, cellIndex) => (
                      <td key={cellIndex}>{cell == null ? '' : String(cell)}</td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section>
        <h3>Canlı API test konsolu</h3>
        <p>`POST /api/b2c-integration/sync-products` — header: `X-B2C-Api-Key`</p>
        <div className="b2c-catalog-actions">
          <button type="button" className="outline" onClick={loadKey}>API Anahtarını Yükle</button>
          <code>{apiKey || 'Anahtar yok'}</code>
        </div>
        <label>
          İstek gövdesi (JSON)
          <textarea rows={10} value={apiBody} onChange={event => setApiBody(event.target.value)} />
        </label>
        <button type="button" onClick={runApiTest}>Gönder</button>
        {apiResponse && (
          <pre><code>{apiResponse}</code></pre>
        )}
      </section>
    </div>
  );
}
