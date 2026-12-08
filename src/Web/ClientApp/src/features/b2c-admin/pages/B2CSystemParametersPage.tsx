import { useEffect, useState } from 'react';
import { errorText } from '../../../shared/api/httpClient';
import {
  getB2CSystemParameters,
  saveB2CSystemParameters,
  type B2CSystemParameters,
} from '../api/b2cAdminApi';

type BoolKey = keyof Pick<
  B2CSystemParameters,
  | 'unpublishWhenOutOfStock'
  | 'hideUncategorizedProducts'
  | 'autoCreateListingForNewProducts'
  | 'useStorePriceWhenB2CPriceZero'
  | 'allowCustomerCancelBeforeShipment'
>;

const boolParams: { key: BoolKey; title: string; description: string }[] = [
  {
    key: 'unpublishWhenOutOfStock',
    title: 'Stok yetersizse yayından kaldır',
    description: 'Kasa satışı, fire, pazaryeri kargosu veya mal girişiyle stok sıfırlandığında vitrinden otomatik çıkarılsın mı?',
  },
  {
    key: 'hideUncategorizedProducts',
    title: 'Kategorisiz ürünleri gizle',
    description: 'Kategorisiz kartlar vitrinde listelenmesin mi?',
  },
  {
    key: 'autoCreateListingForNewProducts',
    title: 'Yeni stok kartlarını B2C listesine ekle',
    description: 'Yeni açılan stok kartları için B2CProductListings satırı otomatik oluşturulsun mu?',
  },
  {
    key: 'useStorePriceWhenB2CPriceZero',
    title: 'B2C fiyatı 0 ise mağaza fiyatını kullan',
    description: 'Listing B2C fiyatı 0 olduğunda mağaza kanal fiyatı geçerli olsun mu?',
  },
  {
    key: 'allowCustomerCancelBeforeShipment',
    title: 'Kargodan önce müşteri iptali',
    description: 'Müşteri henüz paketlenmemiş siparişi iptal edebilsin mi?',
  },
];

export function B2CSystemParametersPage() {
  const [params, setParams] = useState<B2CSystemParameters | null>(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    getB2CSystemParameters()
      .then(setParams)
      .catch(reason => setError(errorText(reason)));
  }, []);

  const save = async () => {
    if (!params) return;
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const saved = await saveB2CSystemParameters(params);
      setParams(saved);
      setMessage('Sistem parametreleri kaydedildi.');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  if (!params) {
    return <p>{error || 'Yükleniyor…'}</p>;
  }

  return (
    <div className="b2c-system-parameters">
      <h2>Sistem Parametreleri</h2>
      <p>Vitrin ve stok motoruna bağlı Evet/Hayır kuralları ile sayısal tamponlar.</p>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}

      <div className="b2c-param-list">
        {boolParams.map(item => (
          <label key={item.key} className="b2c-param-row">
            <div>
              <strong>{item.title}</strong>
              <p>{item.description}</p>
            </div>
            <span className="b2c-param-switch">
              <span aria-hidden="true">{params[item.key] ? 'Evet' : 'Hayır'}</span>
              <input
                type="checkbox"
                role="switch"
                aria-label={item.title}
                checked={params[item.key]}
                onChange={event => setParams({ ...params, [item.key]: event.target.checked })}
              />
            </span>
          </label>
        ))}

        <label className="b2c-param-row">
          <div>
            <strong>Tampon stok adedi</strong>
            <p>Vitrin satılabilir miktarından düşülecek güvenlik tamponu.</p>
          </div>
          <input
            type="number"
            min={0}
            aria-label="Tampon stok adedi"
            value={params.safetyStockBuffer}
            onChange={event => setParams({ ...params, safetyStockBuffer: Number(event.target.value || 0) })}
          />
        </label>

        <label className="b2c-param-row">
          <div>
            <strong>Ödenmeyen havale otomatik iptal (saat)</strong>
            <p>0 = kapalı. Havale ödemesi gelmeyen siparişler için süre.</p>
          </div>
          <input
            type="number"
            min={0}
            aria-label="Havale iptal süresi"
            value={params.unpaidWireTransferCancelHours}
            onChange={event => setParams({ ...params, unpaidWireTransferCancelHours: Number(event.target.value || 0) })}
          />
        </label>
      </div>

      <button type="button" disabled={saving} onClick={save}>Kaydet</button>
    </div>
  );
}
