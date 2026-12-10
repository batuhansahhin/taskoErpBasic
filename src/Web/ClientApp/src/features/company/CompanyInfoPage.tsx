import { type FormEvent, useEffect, useState } from 'react';
import { CAlert, CButton, CCard, CCardBody, CCardFooter, CCardHeader, CCol, CFormInput, CFormLabel, CFormSelect, CRow, CSpinner } from '@coreui/react';
import { ErpPageHeader } from '../../shared/components/coreui';
import { useCompanyProfile } from './useCompanyProfile';

type InfoForm = {
  name: string;
  taxNumber: string;
  quantityPrecision: string;
  pricePrecision: string;
  pricesExcludeVat: boolean;
};

export function CompanyInfoPage() {
  const { profile, error, message, saving, save } = useCompanyProfile();
  const [form, setForm] = useState<InfoForm | null>(null);

  useEffect(() => {
    if (!profile) return;
    setForm({
      name: profile.name ?? '',
      taxNumber: profile.taxNumber ?? '',
      quantityPrecision: String(profile.quantityPrecision ?? 0),
      pricePrecision: String(profile.pricePrecision ?? 2),
      pricesExcludeVat: profile.pricesExcludeVat ?? false,
    });
  }, [profile]);

  const dirty = Boolean(profile && form && (
    form.name !== (profile.name ?? '')
    || form.taxNumber !== (profile.taxNumber ?? '')
    || Number(form.quantityPrecision) !== profile.quantityPrecision
    || Number(form.pricePrecision) !== profile.pricePrecision
    || form.pricesExcludeVat !== profile.pricesExcludeVat));

  const patch = (next: Partial<InfoForm>) => setForm(current => (current ? { ...current, ...next } : current));

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (!form) return;
    await save({
      name: form.name.trim(),
      taxNumber: form.taxNumber.trim() || null,
      quantityPrecision: Number(form.quantityPrecision),
      pricePrecision: Number(form.pricePrecision),
      pricesExcludeVat: form.pricesExcludeVat,
    }, 'Şirket bilgileri kaydedildi.');
  };

  const sample = (digits: string) => (1234.5).toLocaleString('tr-TR', { minimumFractionDigits: Number(digits), maximumFractionDigits: Number(digits) });

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader title="Şirket Bilgileri" subtitle="Firmanın adı, vergi numarası ve fiyat/miktar ön değerleri" />

      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      {!form ? (
        !error && <div className="d-flex align-items-center gap-2 text-body-secondary"><CSpinner size="sm" /> Yükleniyor...</div>
      ) : (
        <form id="company-info-form" onSubmit={submit}>
          <CCard className="tasko-cui-card">
            <CCardHeader className="bg-transparent">
              <h3 className="h6 fw-bold mb-0">Kimlik</h3>
              <small className="text-body-secondary">Belgelerde ve ekranların üstünde görünen firma bilgisi.</small>
            </CCardHeader>
            <CCardBody>
              <CRow className="g-3">
                <CCol md={6}>
                  <CFormLabel htmlFor="company-name">Şirket adı</CFormLabel>
                  <CFormInput size="sm" id="company-name" value={form.name} maxLength={200} required onChange={event => patch({ name: event.target.value })} />
                  <small className="text-body-secondary">Ticari unvan; üst barda ve çıktılarda görünür.</small>
                </CCol>
                <CCol md={6}>
                  <CFormLabel htmlFor="company-tax">Vergi kimlik numarası (VKN)</CFormLabel>
                  <CFormInput size="sm" id="company-tax" value={form.taxNumber} maxLength={11} inputMode="numeric" onChange={event => patch({ taxNumber: event.target.value })} />
                  <small className="text-body-secondary">10 haneli VKN veya şahıs şirketi için 11 haneli TCKN.</small>
                </CCol>
              </CRow>
            </CCardBody>
            <CCardHeader className="bg-transparent border-top">
              <h3 className="h6 fw-bold mb-0">Fiyat ve miktar</h3>
              <small className="text-body-secondary">Yeni kart ve belgelerde gelen ön değerler.</small>
            </CCardHeader>
            <CCardBody>
              <CRow className="g-3">
                <CCol md={4}>
                  <CFormLabel htmlFor="company-quantity-precision">Miktar ondalık hanesi</CFormLabel>
                  <CFormSelect size="sm" id="company-quantity-precision" value={form.quantityPrecision} onChange={event => patch({ quantityPrecision: event.target.value })}>
                    {[0, 1, 2, 3, 4, 5].map(value => <option key={value} value={value}>{value}</option>)}
                  </CFormSelect>
                  <small className="text-body-secondary">Örnek miktar: {sample(form.quantityPrecision)}</small>
                </CCol>
                <CCol md={4}>
                  <CFormLabel htmlFor="company-price-precision">Birim fiyat ondalık hanesi</CFormLabel>
                  <CFormSelect size="sm" id="company-price-precision" value={form.pricePrecision} onChange={event => patch({ pricePrecision: event.target.value })}>
                    {[0, 1, 2, 3, 4, 5].map(value => <option key={value} value={value}>{value}</option>)}
                  </CFormSelect>
                  <small className="text-body-secondary">Örnek fiyat: {sample(form.pricePrecision)} TL</small>
                </CCol>
                <CCol md={4}>
                  <CFormLabel htmlFor="company-vat-default">Fiyatlar</CFormLabel>
                  <CFormSelect size="sm" id="company-vat-default" value={form.pricesExcludeVat ? 'excluded' : 'included'} onChange={event => patch({ pricesExcludeVat: event.target.value === 'excluded' })}>
                    <option value="included">KDV dahil girilir</option>
                    <option value="excluded">KDV hariç girilir</option>
                  </CFormSelect>
                  <small className="text-body-secondary">Kart ve belgelerde fiyat alanının ön değeri.</small>
                </CCol>
              </CRow>
            </CCardBody>
            <CCardFooter className="bg-transparent d-flex align-items-center justify-content-end gap-3 px-4 py-3">
              {dirty && <small className="text-warning-emphasis">Kaydedilmemiş değişiklik var.</small>}
              <CButton id="company-info-save" type="submit" size="sm" color="primary" disabled={saving || !dirty}>
                {saving ? 'Kaydediliyor...' : 'Kaydet'}
              </CButton>
            </CCardFooter>
          </CCard>
        </form>
      )}
    </div>
  );
}
