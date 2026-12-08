import { useMemo, useState } from 'react';
import { errorText } from '../../../shared/api/httpClient';
import {
  getB2CIntegration,
  previewB2CIntegrationQuery,
  type B2CIntegrationQueryPreview,
} from '../api/b2cAdminApi';

const templates = [
  {
    id: 'listings',
    title: 'Yayındaki listingler',
    sql: 'SELECT ProductId, ExternalSku, IsPublished, B2CPrice, DisplayOrder, SyncSource FROM B2CProductListings WHERE IsPublished = 1 ORDER BY DisplayOrder',
  },
  {
    id: 'categories',
    title: 'Vitrin kategori ayarları',
    sql: 'SELECT CategoryId, IsVisibleOnB2C, B2CDisplayName, MenuOrder, ShowAsCollectionBubble FROM B2CCategorySettings ORDER BY MenuOrder',
  },
  {
    id: 'config',
    title: 'Entegrasyon / sistem config',
    sql: 'SELECT CompanyId, IsStorefrontActive, UnpublishWhenOutOfStock, HideUncategorizedProducts, AutoSyncNewProducts, UseStorePriceWhenB2CPriceZero, SafetyStockBuffer FROM B2CIntegrationConfigs',
  },
  {
    id: 'logs',
    title: 'Son entegrasyon logları',
    sql: 'SELECT Id, Source, Operation, AffectedRecords, IsSuccess, CreatedAt FROM B2CIntegrationLogs ORDER BY Id DESC',
  },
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
  const [sql, setSql] = useState(templates[0].sql);
  const [preview, setPreview] = useState<B2CIntegrationQueryPreview | null>(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [apiKey, setApiKey] = useState('');
  const [apiBody, setApiBody] = useState(sampleSyncBody);
  const [apiResponse, setApiResponse] = useState('');

  const columnCount = useMemo(() => preview?.columns.length ?? 0, [preview]);

  const copy = async (value: string) => {
    await navigator.clipboard.writeText(value);
    setMessage('Panoya kopyalandı.');
  };

  const runPreview = async () => {
    setError('');
    setMessage('');
    try {
      const result = await previewB2CIntegrationQuery(sql);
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
      const response = await fetch('/api/b2c-integration/sync-products', {
        method: 'POST',
        credentials: 'include',
        headers: {
          'Content-Type': 'application/json',
          'X-B2C-Api-Key': key,
        },
        body: apiBody,
      });
      const text = await response.text();
      setApiResponse(`${response.status} ${response.statusText}\n${text}`);
      setMessage(response.ok ? 'API çağrısı tamamlandı.' : 'API çağrısı hata döndü.');
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <div className="b2c-integration-queries">
      <h2>Entegrasyon Sorguları</h2>
      <p>İzole B2C tabloları için salt-okunur SQL şablonları ve canlı API test konsolu.</p>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}

      <section>
        <h3>SQL sorgu şablonları</h3>
        <div className="b2c-catalog-actions">
          {templates.map(item => (
            <button
              key={item.id}
              type="button"
              className="outline"
              onClick={() => {
                setSql(item.sql);
                copy(item.sql);
              }}
            >
              {item.title}
            </button>
          ))}
        </div>
        <label>
          SQL
          <textarea rows={5} value={sql} onChange={event => setSql(event.target.value)} />
        </label>
        <div className="b2c-catalog-actions">
          <button type="button" className="outline" onClick={() => copy(sql)}>Kopyala</button>
          <button type="button" onClick={runPreview}>SELECT Önizleme Çalıştır</button>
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
