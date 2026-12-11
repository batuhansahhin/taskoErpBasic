import { useEffect, useState } from 'react';
import { CAlert, CButton, CCard, CCardBody, CCardFooter, CFormInput, CFormSwitch } from '@coreui/react';
import { SlidersHorizontal } from 'lucide-react';
import { ErpPageHeader } from '../../../shared/components/coreui';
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

  const header = (
    <ErpPageHeader
      icon={<SlidersHorizontal size={20} strokeWidth={2.1} />}
      title="Sistem Parametreleri"
      subtitle="Vitrin ve stok motoruna bağlı Evet/Hayır kuralları ile sayısal tamponlar"
    />
  );

  if (!params) {
    return (
      <div className="d-flex flex-column gap-3">
        {header}
        {error ? <CAlert color="danger" className="mb-0">{error}</CAlert> : <p className="text-body-secondary">Yükleniyor…</p>}
      </div>
    );
  }

  const numberRow = (id: string, title: string, description: string, value: number, onChange: (value: number) => void) => (
    <div className="d-flex align-items-center justify-content-between gap-3 py-3 border-bottom">
      <div>
        <label htmlFor={id} className="fw-semibold d-block">{title}</label>
        <small className="text-body-secondary">{description}</small>
      </div>
      <CFormInput id={id} size="sm" type="number" min={0} style={{ maxWidth: 120 }} value={value} onChange={event => onChange(Number(event.target.value || 0))} />
    </div>
  );

  return (
    <div className="d-flex flex-column gap-3 b2c-system-parameters">
      {header}
      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <CCardBody className="py-0">
          {boolParams.map(item => (
            <div key={item.key} className="d-flex align-items-center justify-content-between gap-3 py-3 border-bottom">
              <div>
                <label htmlFor={`param-${item.key}`} className="fw-semibold d-block">{item.title}</label>
                <small className="text-body-secondary">{item.description}</small>
              </div>
              <CFormSwitch
                id={`param-${item.key}`}
                aria-label={item.title}
                label={params[item.key] ? 'Evet' : 'Hayır'}
                checked={params[item.key]}
                onChange={event => setParams({ ...params, [item.key]: event.target.checked })}
              />
            </div>
          ))}
          {numberRow('param-safety-stock', 'Tampon stok adedi', 'Vitrin satılabilir miktarından düşülecek güvenlik tamponu.', params.safetyStockBuffer, value => setParams({ ...params, safetyStockBuffer: value }))}
          <div className="d-flex align-items-center justify-content-between gap-3 py-3 border-bottom">
            <div>
              <label htmlFor="param-storefront-url" className="fw-semibold d-block">Vitrin web adresi</label>
              <small className="text-body-secondary">E-arşiv faturasında satışın yapıldığı adres. Boşsa vitrin siparişi faturalanamaz.</small>
            </div>
            <CFormInput
              id="param-storefront-url"
              size="sm"
              type="url"
              maxLength={200}
              placeholder="https://www.magazaniz.com.tr"
              style={{ maxWidth: 280 }}
              value={params.storefrontUrl ?? ''}
              onChange={event => setParams({ ...params, storefrontUrl: event.target.value })}
            />
          </div>
          {numberRow('param-wire-cancel', 'Ödenmeyen havale otomatik iptal (saat)', '0 = kapalı. Havale ödemesi gelmeyen siparişler için süre.', params.unpaidWireTransferCancelHours, value => setParams({ ...params, unpaidWireTransferCancelHours: value }))}
        </CCardBody>
        <CCardFooter className="bg-transparent d-flex justify-content-end px-4 py-3">
          <CButton id="b2c-params-save" type="button" size="sm" color="primary" disabled={saving} onClick={save}>
            {saving ? 'Kaydediliyor...' : 'Kaydet'}
          </CButton>
        </CCardFooter>
      </CCard>
    </div>
  );
}
