import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCardHeader,
  CCol,
  CFormInput,
  CFormCheck,
  CFormLabel,
  CFormSelect,
  CFormTextarea,
  CNav,
  CNavItem,
  CNavLink,
  CRow,
} from '@coreui/react';
import { FileText, Palette } from 'lucide-react';
import { panelPath } from '../../../app/surfaces';
import { ErpPageHeader } from '../../../shared/components/coreui';
import { errorText } from '../../../shared/api/httpClient';
import {
  getB2CSettings,
  saveB2CSettings,
  uploadB2CLogo,
  type B2CSettings,
} from '../api/b2cAdminApi';
import { StorefrontLivePreview } from '../components/StorefrontLivePreview';

type TabId = 'brand' | 'banner' | 'shipping' | 'legal';

type TextKey = {
  [K in keyof B2CSettings]-?: B2CSettings[K] extends string | null | undefined ? K : never;
}[keyof B2CSettings];

const tabs: { id: TabId; label: string }[] = [
  { id: 'brand', label: 'Marka & Tema' },
  { id: 'banner', label: 'Banner & Fırsat Alanı' },
  { id: 'shipping', label: 'Kargo & Havale' },
  { id: 'legal', label: 'İletişim & Yasal Metinler' },
];

const palettes = [
  { id: 'forest', name: 'Orman Yeşili', color: '#0F5C4C' },
  { id: 'terracotta', name: 'Terracotta', color: '#C45C26' },
  { id: 'navy', name: 'Gece Mavisi', color: '#1B3A5F' },
  { id: 'anthracite', name: 'Antrasit', color: '#2D3436' },
] as const;

const emptySettings: B2CSettings = {
  hideUncategorizedProducts: true,
  hideOutOfStockProducts: true,
  safetyStockBuffer: 0,
  storefrontTitle: '',
  announcementText: '',
  heroBannerText: '',
  logoUrl: '',
  primaryColor: '#0F5C4C',
  contactAddress: '',
  contactPhone: '',
  contactEmail: '',
  taxOffice: '',
  aboutText: '',
  deliveryReturnsText: '',
  distanceSalesText: '',
  kvkkText: '',
  b2CShippingFee: 0,
  b2CFreeShippingThreshold: 0,
  b2CBankAccountInfo: '',
  b2CCollectionBankAccountId: null,
  bankAccountOptions: [],
  b2CStorePickupEnabled: false,
};

function shopName(form: B2CSettings) {
  return form.storefrontTitle?.trim() || 'Mağazanız';
}

function shopAddress(form: B2CSettings) {
  return form.contactAddress?.trim() || '[Adresinizi girin]';
}

function deliveryTemplate(form: B2CSettings) {
  const name = shopName(form);
  const address = shopAddress(form);
  return [
    `${name} olarak siparişlerinizi Türkiye geneline kargo firmaları aracılığıyla gönderiyoruz.`,
    `Teslimat süresi genellikle 1-3 iş günüdür. Kargoya verilen siparişler için takip numarası SMS veya e-posta ile paylaşılır.`,
    `Cayma hakkı kapsamında, ürünü teslim aldığınız tarihten itibaren 14 gün içinde iade talebinde bulunabilirsiniz.`,
    `İade edilecek ürünlerin kullanılmamış, etiketli ve orijinal ambalajında olması gerekir.`,
    `İade adresi: ${address}`,
    `Sorularınız için ${form.contactEmail?.trim() || 'destek@ornek.com'} veya ${form.contactPhone?.trim() || 'telefon numaranız'} üzerinden bize ulaşabilirsiniz.`,
  ].join('\n\n');
}

function distanceSalesTemplate(form: B2CSettings) {
  const name = shopName(form);
  const address = shopAddress(form);
  return [
    `SATICI: ${name}`,
    `Adres: ${address}`,
    `Telefon: ${form.contactPhone?.trim() || '—'}`,
    `E-posta: ${form.contactEmail?.trim() || '—'}`,
    `Vergi dairesi: ${form.taxOffice?.trim() || '—'}`,
    '',
    'İşbu Mesafeli Satış Sözleşmesi, alıcının elektronik ortamda sipariş verdiği ürünlerin satışı ve teslimine ilişkindir.',
    'Ürünlerin temel nitelikleri, vergiler dahil satış bedeli, ödeme ve teslimat bilgileri sipariş özeti ekranında yer alır.',
    'Alıcı, siparişi onaylamadan önce sözleşme koşullarını okuduğunu ve kabul ettiğini beyan eder.',
    'Cayma hakkı, 6502 sayılı Kanun ve Mesafeli Sözleşmeler Yönetmeliği hükümlerine göre 14 gündür.',
    `İade ve teslimat işlemleri ${name} politikalarına ve yasal mevzuata uygun yürütülür.`,
  ].join('\n');
}

function kvkkTemplate(form: B2CSettings) {
  const name = shopName(form);
  const address = shopAddress(form);
  return [
    `${name} ("Şirket") olarak, 6698 sayılı Kişisel Verilerin Korunması Kanunu ("KVKK") kapsamında veri sorumlusu sıfatıyla hareket ediyoruz.`,
    `İletişim adresi: ${address}`,
    `İletişim: ${[form.contactEmail?.trim(), form.contactPhone?.trim()].filter(Boolean).join(' · ') || '—'}`,
    '',
    'Toplanan kişisel veriler; sipariş süreçlerinin yürütülmesi, müşteri ilişkileri, yasal yükümlülüklerin yerine getirilmesi ve hizmet kalitesinin artırılması amaçlarıyla işlenir.',
    'Verileriniz, kanunen zorunlu haller ve hizmetin gerektirdiği süre boyunca saklanır; üçüncü kişilere yalnızca yasal zorunluluk veya hizmet sağlayıcı ilişkileri çerçevesinde aktarılabilir.',
    'KVKK md. 11 kapsamındaki haklarınızı kullanmak için yukarıdaki iletişim kanallarından bize başvurabilirsiniz.',
  ].join('\n');
}

export function B2CSettingsPage() {
  const [form, setForm] = useState<B2CSettings>(emptySettings);
  const [tab, setTab] = useState<TabId>('brand');
  const [previewMode, setPreviewMode] = useState<'desktop' | 'mobile'>('desktop');
  const [error, setError] = useState('');
  const [saved, setSaved] = useState('');
  const [uploading, setUploading] = useState(false);
  const [saving, setSaving] = useState(false);
  const logoInputId = useId();
  const fileRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    getB2CSettings()
      .then(settings => setForm({
        ...emptySettings,
        ...settings,
        primaryColor: settings.primaryColor || '#0F5C4C',
      }))
      .catch(reason => setError(errorText(reason)));
  }, []);

  const update = (patch: Partial<B2CSettings>) => setForm(current => ({ ...current, ...patch }));

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setSaved('');
    try {
      const next = await saveB2CSettings({
        ...form,
        primaryColor: (form.primaryColor || '#0F5C4C').toUpperCase(),
      });
      setForm({ ...emptySettings, ...next, primaryColor: next.primaryColor || '#0F5C4C' });
      setSaved('Vitrin ayarları kaydedildi.');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const onLogoFile = async (file: File | undefined) => {
    if (!file) return;
    setError('');
    setSaved('');
    setUploading(true);
    try {
      const next = await uploadB2CLogo(file);
      setForm({ ...emptySettings, ...next, primaryColor: next.primaryColor || form.primaryColor || '#0F5C4C' });
      setSaved('Logo yüklendi.');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setUploading(false);
      if (fileRef.current) fileRef.current.value = '';
    }
  };

  const field = (
    id: string,
    label: string,
    key: TextKey,
    options: { maxLength: number; rows?: number; placeholder?: string; col?: number } = { maxLength: 120 },
  ) => (
    <CCol md={options.col ?? 12}>
      <CFormLabel htmlFor={id}>{label}</CFormLabel>
      {options.rows ? (
        <CFormTextarea id={id} maxLength={options.maxLength} rows={options.rows} value={form[key] ?? ''} onChange={event => update({ [key]: event.target.value })} />
      ) : (
        <CFormInput id={id} size="sm" maxLength={options.maxLength} placeholder={options.placeholder} value={form[key] ?? ''} onChange={event => update({ [key]: event.target.value })} />
      )}
    </CCol>
  );

  const legalBlock = (id: string, label: string, key: TextKey, template: (source: B2CSettings) => string) => (
    <CCol xs={12}>
      <div className="d-flex align-items-center justify-content-between gap-2 mb-1">
        <CFormLabel htmlFor={id} className="mb-0">{label}</CFormLabel>
        <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => update({ [key]: template(form) })}>
          <FileText size={14} aria-hidden="true" />
          <span>Örnek Şablon Doldur</span>
        </CButton>
      </div>
      <CFormTextarea id={id} maxLength={4000} rows={5} value={form[key] ?? ''} onChange={event => update({ [key]: event.target.value })} />
    </CCol>
  );

  const validColor = /^#[0-9A-F]{6}$/i.test(form.primaryColor || '') ? (form.primaryColor as string) : '#0F5C4C';

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader
        icon={<Palette size={20} strokeWidth={2.1} />}
        title="Vitrin Ayarları ve Tasarım"
        subtitle="Solda düzenleyin, sağda canlı vitrin önizlemesini anlık görün"
        actions={(
          <CButton id="b2c-settings-save" type="submit" form="b2c-settings" size="sm" color="primary" disabled={saving}>
            {saving ? 'Kaydediliyor...' : 'Kaydet'}
          </CButton>
        )}
      />

      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {saved && <CAlert color="success" className="mb-0">{saved}</CAlert>}

      <div className="b2c-designer-grid">
        <CCard className="tasko-cui-card">
          <CCardHeader className="bg-transparent pb-0 border-0">
            <CNav variant="underline" role="tablist" aria-label="Vitrin ayar sekmeleri">
              {tabs.map(item => (
                <CNavItem key={item.id}>
                  <CNavLink as="button" type="button" role="tab" aria-selected={tab === item.id} active={tab === item.id} onClick={() => setTab(item.id)}>
                    {item.label}
                  </CNavLink>
                </CNavItem>
              ))}
            </CNav>
          </CCardHeader>
          <CCardBody>
            <form id="b2c-settings" onSubmit={save}>
              {tab === 'brand' && (
                <CRow className="g-3" role="tabpanel">
                  {field('b2c-title', 'Mağaza başlığı', 'storefrontTitle', { maxLength: 120 })}

                  <CCol xs={12}>
                    <div className="b2c-logo-drop">
                      <input
                        ref={fileRef}
                        id={logoInputId}
                        type="file"
                        accept="image/jpeg,image/png,image/webp,image/gif"
                        hidden
                        onChange={event => void onLogoFile(event.target.files?.[0])}
                      />
                      <label
                        htmlFor={logoInputId}
                        className={uploading ? 'is-busy' : undefined}
                        onDragOver={event => event.preventDefault()}
                        onDrop={event => {
                          event.preventDefault();
                          void onLogoFile(event.dataTransfer.files?.[0]);
                        }}
                      >
                        {form.logoUrl ? (
                          <img src={form.logoUrl} alt="Mağaza logosu önizleme" />
                        ) : (
                          <span className="b2c-logo-placeholder">Logo</span>
                        )}
                        <div>
                          <strong>{uploading ? 'Yükleniyor…' : 'Logo yükle'}</strong>
                          <em>PNG, JPG, WEBP veya GIF · tıklayın veya sürükleyip bırakın</em>
                        </div>
                      </label>
                      <CFormInput
                        id="b2c-logo"
                        size="sm"
                        maxLength={500}
                        placeholder="veya logo URL"
                        aria-label="Logo URL"
                        value={form.logoUrl ?? ''}
                        onChange={event => update({ logoUrl: event.target.value })}
                      />
                    </div>
                  </CCol>

                  <CCol xs={12}>
                    <div className="form-label">Hazır renk paletleri</div>
                    <div className="d-flex flex-wrap gap-2">
                      {palettes.map(palette => {
                        const active = form.primaryColor?.toUpperCase() === palette.color;
                        return (
                          <CButton
                            key={palette.id}
                            type="button"
                            size="sm"
                            color={active ? 'primary' : 'light'}
                            className={active ? undefined : 'tasko-btn-outline'}
                            aria-pressed={active}
                            onClick={() => update({ primaryColor: palette.color })}
                          >
                            <span className="b2c-swatch" style={{ ['--swatch' as string]: palette.color }} aria-hidden="true" />
                            <span>{palette.name}</span>
                          </CButton>
                        );
                      })}
                    </div>
                  </CCol>

                  <CCol md={6}>
                    <CFormLabel htmlFor="b2c-primary-hex">Ana tema rengi</CFormLabel>
                    <div className="d-flex gap-2">
                      <CFormInput
                        id="b2c-primary-color"
                        type="color"
                        size="sm"
                        aria-label="Ana tema rengi seçici"
                        className="form-control-color"
                        value={validColor}
                        onChange={event => update({ primaryColor: event.target.value.toUpperCase() })}
                      />
                      <CFormInput
                        id="b2c-primary-hex"
                        size="sm"
                        maxLength={7}
                        className="font-monospace"
                        value={form.primaryColor || '#0F5C4C'}
                        onChange={event => {
                          const value = event.target.value.toUpperCase();
                          if (/^#[0-9A-F]{0,6}$/.test(value)) update({ primaryColor: value });
                        }}
                      />
                    </div>
                  </CCol>

                  <CCol xs={12}>
                    <small className="text-body-secondary">
                      Stok gizleme, kategorisiz ürün ve tampon stok ayarları{' '}
                      <Link className="tasko-code-link" to={panelPath('/b2c/parametreler')}>Sistem Parametreleri</Link> sayfasındadır.
                    </small>
                  </CCol>
                </CRow>
              )}

              {tab === 'banner' && (
                <CRow className="g-3" role="tabpanel">
                  {field('b2c-announcement', 'Duyuru şeridi', 'announcementText', { maxLength: 240 })}
                  {field('b2c-hero', 'Hero banner metni', 'heroBannerText', { maxLength: 300, rows: 4 })}
                  <CCol xs={12}>
                    <small className="text-body-secondary">Duyuru metni üst şeritte ve sağdaki fırsat kartında birlikte güncellenir.</small>
                  </CCol>
                </CRow>
              )}

              {tab === 'shipping' && (
                <CRow className="g-3" role="tabpanel">
                  <CCol md={6}>
                    <CFormLabel htmlFor="b2c-shipping-fee">Kargo ücreti (TL)</CFormLabel>
                    <CFormInput id="b2c-shipping-fee" size="sm" type="number" min="0" step="0.01" value={form.b2CShippingFee} onChange={event => update({ b2CShippingFee: Number(event.target.value || 0) })} />
                  </CCol>
                  <CCol md={6}>
                    <CFormLabel htmlFor="b2c-shipping-threshold">Ücretsiz kargo baremi (TL)</CFormLabel>
                    <CFormInput id="b2c-shipping-threshold" size="sm" type="number" min="0" step="0.01" value={form.b2CFreeShippingThreshold} onChange={event => update({ b2CFreeShippingThreshold: Number(event.target.value || 0) })} />
                  </CCol>
                  <CCol md={12}>
                    <CFormCheck
                      id="b2c-store-pickup"
                      label="Mağazadan teslim seçeneği"
                      checked={Boolean(form.b2CStorePickupEnabled)}
                      onChange={event => update({ b2CStorePickupEnabled: event.target.checked })}
                    />
                    <small className="text-body-secondary">Açıksa müşteri ödeme adımında mağazadan teslimi seçebilir; kargo ücreti alınmaz. Teslim adresi olarak iletişim adresi gösterilir.</small>
                  </CCol>
                  {field('b2c-bank', 'Havale / EFT IBAN', 'b2CBankAccountInfo', { maxLength: 300, rows: 4 })}
                  <CCol md={6}>
                    <CFormLabel htmlFor="b2c-collection-bank">Tahsilat banka hesabı</CFormLabel>
                    <CFormSelect
                      id="b2c-collection-bank"
                      size="sm"
                      value={form.b2CCollectionBankAccountId ?? ''}
                      onChange={event => update({ b2CCollectionBankAccountId: event.target.value ? Number(event.target.value) : null })}
                    >
                      <option value="">Seçilmedi</option>
                      {(form.bankAccountOptions ?? []).map(option => (
                        <option key={option.id} value={option.id}>{option.code} · {option.name}</option>
                      ))}
                    </CFormSelect>
                    <small className="text-body-secondary">Kart ve havale ödemeleri onaylanınca bu hesaba Gelen Havale olarak işlenir. Seçilmezse vitrinde kart ve havale ile sipariş alınmaz.</small>
                  </CCol>
                </CRow>
              )}

              {tab === 'legal' && (
                <CRow className="g-3" role="tabpanel">
                  {field('b2c-address', 'İletişim adresi', 'contactAddress', { maxLength: 400, rows: 2 })}
                  {field('b2c-phone', 'Telefon', 'contactPhone', { maxLength: 40, col: 4 })}
                  {field('b2c-email', 'E-posta', 'contactEmail', { maxLength: 120, col: 4 })}
                  {field('b2c-tax-office', 'Vergi dairesi', 'taxOffice', { maxLength: 120, col: 4 })}
                  {field('b2c-about', 'Hakkımızda', 'aboutText', { maxLength: 4000, rows: 4 })}
                  {legalBlock('b2c-delivery', 'Teslimat ve İade', 'deliveryReturnsText', deliveryTemplate)}
                  {legalBlock('b2c-distance', 'Mesafeli Satış Sözleşmesi', 'distanceSalesText', distanceSalesTemplate)}
                  {legalBlock('b2c-kvkk', 'KVKK', 'kvkkText', kvkkTemplate)}
                </CRow>
              )}
            </form>
          </CCardBody>
          <CCardFooter className="bg-transparent d-flex justify-content-end px-4 py-3">
            <CButton type="submit" form="b2c-settings" size="sm" color="primary" disabled={saving}>
              {saving ? 'Kaydediliyor...' : 'Kaydet'}
            </CButton>
          </CCardFooter>
        </CCard>

        <StorefrontLivePreview form={form} mode={previewMode} onModeChange={setPreviewMode} />
      </div>
    </div>
  );
}
