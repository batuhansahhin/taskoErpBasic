import { useEffect, useState } from 'react';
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

  if (!config) {
    return <p>{error || 'Yükleniyor…'}</p>;
  }

  return (
    <div className="b2c-integration-page">
      <h2>B2C Entegrasyon</h2>
      <p>Vitrin verileri `B2CProductListings` ve `B2CCategorySettings` tablolarında çekirdek ERP’den izole tutulur.</p>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}

      <section>
        <h3>Vitrin durumu</h3>
        <label>
          <input
            type="checkbox"
            role="switch"
            checked={config.isStorefrontActive}
            onChange={event => setConfig({ ...config, isStorefrontActive: event.target.checked })}
          />
          Vitrin aktif (kapalıysa bakım / boş vitrin)
        </label>
        <p>
          Listing: {config.listingCount} · Yayında: {config.publishedCount} · Kategori ayarı: {config.categorySettingCount}
        </p>
      </section>

      <section>
        <h3>API anahtarı</h3>
        <div className="b2c-catalog-actions">
          <code>{config.apiKey || config.apiKeyMasked || 'Henüz oluşturulmadı'}</code>
          <button type="button" className="outline" disabled={!config.apiKey} onClick={() => config.apiKey && copy(config.apiKey)}>
            Kopyala
          </button>
          <button type="button" onClick={() => persist(true)}>API Anahtarı Oluştur / Yenile</button>
        </div>
        {config.apiKey && <p role="alert">Bu anahtar yalnızca şimdi gösteriliyor; kopyalayıp güvenli bir yerde saklayın.</p>}
        <p>Dış çağrılarda `X-B2C-Api-Key` header’ı kullanın. Kayıtlı anahtar yalnızca maskeli görünür; kaybedilirse yenileyin.</p>
      </section>

      <section>
        <h3>Otomasyon kuralları</h3>
        <label>
          Webhook URL
          <input value={webhookUrl} onChange={event => setWebhookUrl(event.target.value)} placeholder="https://..." />
        </label>
        <label>
          <input
            type="checkbox"
            checked={config.autoSyncNewProducts}
            onChange={event => setConfig({ ...config, autoSyncNewProducts: event.target.checked })}
          />
          Yeni ürünleri otomatik listing’e ekle
        </label>
        <label>
          Senkron aralığı (dk)
          <input
            type="number"
            min={5}
            max={1440}
            value={config.syncIntervalMinutes}
            onChange={event => setConfig({ ...config, syncIntervalMinutes: Number(event.target.value || 60) })}
          />
        </label>
        <button type="button" onClick={() => persist(false)}>Kaydet</button>
      </section>

      <section>
        <h3>Veritabanı &amp; API Müdahale Rehberi</h3>
        {schema && (
          <>
            <div className="table-scroll">
              <table>
                <thead>
                  <tr>
                    <th>Tablo</th>
                    <th>Kolonlar</th>
                  </tr>
                </thead>
                <tbody>
                  {schema.tables.map(table => (
                    <tr key={table.tableName}>
                      <td><code>{table.tableName}</code></td>
                      <td>{table.columns.join(', ')}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <h4>Örnek SQL</h4>
            {schema.sampleSql.map(sample => (
              <pre key={sample}>
                <button type="button" className="outline" onClick={() => copy(sample)}>Kopyala</button>
                <code>{sample}</code>
              </pre>
            ))}
            <h4>Örnek API</h4>
            {schema.sampleApi.map(sample => (
              <pre key={sample}>
                <button type="button" className="outline" onClick={() => copy(sample)}>Kopyala</button>
                <code>{sample}</code>
              </pre>
            ))}
          </>
        )}
      </section>

      <section>
        <h3>Entegrasyon işlem logları</h3>
        <div className="table-scroll">
          <table id="b2c-integration-logs">
            <thead>
              <tr>
                <th>Zaman</th>
                <th>Kaynak</th>
                <th>İşlem</th>
                <th>Kayıt</th>
                <th>Sonuç</th>
                <th>Detay</th>
              </tr>
            </thead>
            <tbody>
              {logs.length === 0 && <tr><td colSpan={6}>Log yok.</td></tr>}
              {logs.map(log => (
                <tr key={log.id}>
                  <td>{new Date(log.createdAt).toLocaleString('tr-TR')}</td>
                  <td>{log.source}</td>
                  <td>{log.operation}</td>
                  <td>{log.affectedRecords}</td>
                  <td>{log.isSuccess ? 'OK' : 'Hata'}</td>
                  <td>{log.detail}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
