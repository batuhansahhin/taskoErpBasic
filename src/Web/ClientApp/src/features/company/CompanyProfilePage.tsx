import { type FormEvent, useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCardHeader,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Building2, Maximize2, PanelRight } from 'lucide-react';
import { ErpPageHeader } from '../../shared/components/coreui';
import { type ThemeMode, useTheme } from '../../components/ThemeContext';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import { type CompanyProfile, type CompanySeries, getCompanyProfile, saveCompanyProfile } from './api/companyApi';

type Series = CompanySeries;

export function CompanyProfilePage() {
  const { theme, setTheme } = useTheme();
  const { formDisplayMode, setFormDisplayMode } = useUiPreferences();
  const [name, setName] = useState('');
  const [taxNumber, setTaxNumber] = useState('');
  const [quantityPrecision, setQuantityPrecision] = useState('0');
  const [pricePrecision, setPricePrecision] = useState('2');
  const [pricesExcludeVat, setPricesExcludeVat] = useState(false);
  const [series, setSeries] = useState<Series[]>([]);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const apply = (profile: CompanyProfile) => {
    setName(profile.name ?? '');
    setTaxNumber(profile.taxNumber ?? '');
    setQuantityPrecision(String(profile.quantityPrecision ?? 0));
    setPricePrecision(String(profile.pricePrecision ?? 2));
    setPricesExcludeVat(profile.pricesExcludeVat ?? false);
    setSeries(profile.series ?? []);
    window.dispatchEvent(new CustomEvent('tasko-company', { detail: profile.name }));
  };

  useEffect(() => {
    getCompanyProfile().then(apply).catch(reason => setError(errorText(reason)));
  }, []);

  const updateSeries = (key: string, field: 'prefix' | 'digits', value: string) => {
    setSeries(current => current.map(item => item.key === key ? { ...item, [field]: field === 'digits' ? Number(value) : value } : item));
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const profile = await saveCompanyProfile({
        name,
        taxNumber,
        quantityPrecision: Number(quantityPrecision),
        pricePrecision: Number(pricePrecision),
        pricesExcludeVat,
        series: series.map(item => ({ key: item.key, prefix: item.prefix, digits: Number(item.digits) })),
      });
      apply(profile);
      setMessage('Firma tanımları kaydedildi.');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader
        icon={<Building2 size={20} strokeWidth={2.1} />}
        title="Firma Tanımları"
        subtitle="Şirket bilgileri, ondalık hassasiyetleri ve belge numara serileri"
      />

      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      <form id="company-form" onSubmit={save} className="d-flex flex-column gap-3">
        <CCard className="tasko-cui-card">
          <CCardHeader className="bg-transparent">
            <h3 className="h6 fw-bold mb-0">Şirket Bilgileri</h3>
          </CCardHeader>
          <CCardBody>
            <CRow className="g-3">
              <CCol md={6}>
                <CFormLabel htmlFor="company-name">Şirket Adı</CFormLabel>
                <CFormInput size="sm" id="company-name" value={name} maxLength={200} onChange={event => setName(event.target.value)} required />
              </CCol>
              <CCol md={6}>
                <CFormLabel htmlFor="company-tax">VKN</CFormLabel>
                <CFormInput size="sm" id="company-tax" value={taxNumber} maxLength={11} onChange={event => setTaxNumber(event.target.value)} />
              </CCol>
              <CCol md={6}>
                <CFormLabel htmlFor="company-quantity-precision">Miktar Hassasiyeti</CFormLabel>
                <CFormInput size="sm" id="company-quantity-precision" type="number" min="0" max="5" value={quantityPrecision} onChange={event => setQuantityPrecision(event.target.value)} required />
              </CCol>
              <CCol md={6}>
                <CFormLabel htmlFor="company-price-precision">Birim Fiyat Hassasiyeti</CFormLabel>
                <CFormInput size="sm" id="company-price-precision" type="number" min="0" max="5" value={pricePrecision} onChange={event => setPricePrecision(event.target.value)} required />
              </CCol>
              <CCol md={6}>
                <CFormLabel htmlFor="company-vat-default">Fiyat KDV Ön Değeri</CFormLabel>
                <CFormSelect size="sm" id="company-vat-default" value={pricesExcludeVat ? 'excluded' : 'included'} onChange={event => setPricesExcludeVat(event.target.value === 'excluded')}>
                  <option value="included">KDV Dahil</option>
                  <option value="excluded">KDV Hariç</option>
                </CFormSelect>
              </CCol>
            </CRow>
          </CCardBody>
        </CCard>

        <CCard className="tasko-cui-card">
          <CCardHeader className="bg-transparent">
            <h3 className="h6 fw-bold mb-0">Kart Açma ve Fiş Kalıpları</h3>
          </CCardHeader>
          <CCardBody className="p-0">
            <CTable hover responsive className="tasko-cui-table mb-0" id="company-series">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Kalıp</CTableHeaderCell>
                  <CTableHeaderCell>Önek</CTableHeaderCell>
                  <CTableHeaderCell>Hane</CTableHeaderCell>
                  <CTableHeaderCell>Sıradaki Numara</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {series.map(item => (
                  <CTableRow key={item.key}>
                    <CTableDataCell><strong>{item.title}</strong></CTableDataCell>
                    <CTableDataCell style={{ maxWidth: '9rem' }}>
                      <CFormInput size="sm" aria-label={`${item.title} önek`} value={item.prefix} maxLength={6} onChange={event => updateSeries(item.key, 'prefix', event.target.value)} />
                    </CTableDataCell>
                    <CTableDataCell style={{ maxWidth: '7rem' }}>
                      <CFormInput size="sm" aria-label={`${item.title} hane`} type="number" min="1" max="10" value={item.digits} onChange={event => updateSeries(item.key, 'digits', event.target.value)} />
                    </CTableDataCell>
                    <CTableDataCell className="font-monospace">{item.nextNumber}</CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          </CCardBody>
          <CCardFooter className="bg-transparent d-flex justify-content-end px-4 py-3">
            <CButton id="company-save" type="submit" size="sm" color="primary" disabled={saving}>
              {saving ? 'Kaydediliyor...' : 'Kaydet'}
            </CButton>
          </CCardFooter>
        </CCard>
      </form>

      <CCard className="tasko-cui-card">
        <CCardHeader className="bg-transparent">
          <h3 className="h6 fw-bold mb-0">Görünüm ve Erişilebilirlik</h3>
        </CCardHeader>
        <CCardBody className="d-flex flex-column gap-4">
          <div className="d-flex flex-wrap align-items-center justify-content-between gap-3">
            <div>
              <div className="fw-semibold">Tema</div>
              <small className="text-body-secondary">
                Üst bardan Açık/Koyu tema arasında hızlıca geçebilir veya buradan işletim sistemi temasını izleyebilirsiniz.
              </small>
            </div>
            <div style={{ minWidth: '200px' }}>
              <CFormSelect
                id="ui-pref-theme"
                size="sm"
                aria-label="Tema seçimi"
                value={theme}
                onChange={event => setTheme(event.target.value as ThemeMode)}
              >
                <option value="light">Açık Tema</option>
                <option value="dark">Koyu Tema</option>
                <option value="auto">Sistem (Otomatik)</option>
              </CFormSelect>
            </div>
          </div>

          <div className="d-flex flex-wrap align-items-center justify-content-between gap-3 pt-3 border-top">
            <div>
              <div className="fw-semibold">Form Açılış Modu</div>
              <small className="text-body-secondary">
                "+ Yeni" ve "İncele / Değiştir" formlarının tam sayfa mı yoksa sağdan açılan yandan panel (drawer) içinde mi açılacağını belirler.
              </small>
            </div>
            <div className="d-inline-flex gap-2" role="group" aria-label="Form açılış modu">
              <CButton
                type="button"
                size="sm"
                color={formDisplayMode === 'page' ? 'primary' : 'light'}
                className={formDisplayMode === 'page' ? undefined : 'tasko-btn-outline'}
                onClick={() => setFormDisplayMode('page')}
              >
                <Maximize2 size={14} className="me-1" aria-hidden="true" />
                Tam Sayfa
              </CButton>
              <CButton
                type="button"
                size="sm"
                color={formDisplayMode === 'drawer' ? 'primary' : 'light'}
                className={formDisplayMode === 'drawer' ? undefined : 'tasko-btn-outline'}
                onClick={() => setFormDisplayMode('drawer')}
              >
                <PanelRight size={14} className="me-1" aria-hidden="true" />
                Yandan Panel
              </CButton>
            </div>
          </div>
        </CCardBody>
      </CCard>
    </div>
  );
}
