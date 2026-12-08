import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { panelPath } from '../../../app/surfaces';
import { errorText } from '../../../shared/api/httpClient';
import {
  getB2CSettings,
  saveB2CSettings,
  uploadB2CLogo,
  type B2CSettings,
} from '../api/b2cAdminApi';
import { StorefrontLivePreview } from '../components/StorefrontLivePreview';

type TabId = 'brand' | 'banner' | 'shipping' | 'legal';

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

  return (
    <div className="b2c-designer">
      <header className="b2c-designer-head">
        <div>
          <h2>Vitrin Ayarları ve Tasarım</h2>
          <p>Sol tarafta düzenleyin, sağda canlı vitrin önizlemesini anlık görün.</p>
        </div>
        <button type="submit" form="b2c-settings">Kaydet</button>
      </header>

      {error && <p role="alert">{error}</p>}
      {saved && <p className="b2c-designer-ok">{saved}</p>}

      <div className="b2c-designer-grid">
        <section className="b2c-designer-editor">
          <div className="b2c-designer-tabs" role="tablist" aria-label="Vitrin ayar sekmeleri">
            {tabs.map(item => (
              <button
                key={item.id}
                type="button"
                role="tab"
                aria-selected={tab === item.id}
                className={tab === item.id ? 'is-active' : undefined}
                onClick={() => setTab(item.id)}
              >
                {item.label}
              </button>
            ))}
          </div>

          <form id="b2c-settings" onSubmit={save}>
            {tab === 'brand' && (
              <div className="b2c-designer-pane" role="tabpanel">
                <label>
                  Mağaza başlığı
                  <input
                    id="b2c-title"
                    maxLength={120}
                    value={form.storefrontTitle ?? ''}
                    onChange={event => update({ storefrontTitle: event.target.value })}
                  />
                </label>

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
                  <input
                    id="b2c-logo"
                    maxLength={500}
                    placeholder="veya logo URL"
                    value={form.logoUrl ?? ''}
                    onChange={event => update({ logoUrl: event.target.value })}
                  />
                </div>

                <fieldset className="b2c-palette">
                  <legend>Hazır renk paletleri</legend>
                  <div className="b2c-palette-grid">
                    {palettes.map(palette => (
                      <button
                        key={palette.id}
                        type="button"
                        className={form.primaryColor?.toUpperCase() === palette.color ? 'is-active' : undefined}
                        style={{ ['--swatch' as string]: palette.color }}
                        onClick={() => update({ primaryColor: palette.color })}
                      >
                        <span className="b2c-swatch" />
                        {palette.name}
                      </button>
                    ))}
                  </div>
                </fieldset>

                <label className="b2c-hex-picker">
                  Ana tema rengi
                  <div>
                    <input
                      id="b2c-primary-color"
                      type="color"
                      value={/^#[0-9A-F]{6}$/i.test(form.primaryColor || '') ? (form.primaryColor as string) : '#0F5C4C'}
                      onChange={event => update({ primaryColor: event.target.value.toUpperCase() })}
                    />
                    <input
                      id="b2c-primary-hex"
                      maxLength={7}
                      value={form.primaryColor || '#0F5C4C'}
                      onChange={event => {
                        const value = event.target.value.toUpperCase();
                        if (/^#[0-9A-F]{0,6}$/.test(value)) update({ primaryColor: value });
                      }}
                    />
                  </div>
                </label>

                <p className="b2c-designer-note">
                  Stok gizleme, kategorisiz ürün ve tampon stok ayarları{' '}
                  <Link to={panelPath('/b2c/parametreler')}>Sistem Parametreleri</Link> sayfasındadır.
                </p>
              </div>
            )}

            {tab === 'banner' && (
              <div className="b2c-designer-pane" role="tabpanel">
                <label>
                  Duyuru şeridi
                  <input
                    id="b2c-announcement"
                    maxLength={240}
                    value={form.announcementText ?? ''}
                    onChange={event => update({ announcementText: event.target.value })}
                  />
                </label>
                <label>
                  Asimetrik hero banner metni
                  <textarea
                    id="b2c-hero"
                    maxLength={300}
                    rows={4}
                    value={form.heroBannerText ?? ''}
                    onChange={event => update({ heroBannerText: event.target.value })}
                  />
                </label>
                <p className="b2c-designer-note">
                  Duyuru metni üst şeritte ve sağdaki fırsat kartında birlikte güncellenir.
                </p>
              </div>
            )}

            {tab === 'shipping' && (
              <div className="b2c-designer-pane" role="tabpanel">
                <label>
                  Kargo ücreti
                  <input
                    id="b2c-shipping-fee"
                    type="number"
                    min="0"
                    step="0.01"
                    value={form.b2CShippingFee}
                    onChange={event => update({ b2CShippingFee: Number(event.target.value || 0) })}
                  />
                </label>
                <label>
                  Ücretsiz kargo baremi
                  <input
                    id="b2c-shipping-threshold"
                    type="number"
                    min="0"
                    step="0.01"
                    value={form.b2CFreeShippingThreshold}
                    onChange={event => update({ b2CFreeShippingThreshold: Number(event.target.value || 0) })}
                  />
                </label>
                <label>
                  Havale / EFT IBAN
                  <textarea
                    id="b2c-bank"
                    maxLength={300}
                    rows={4}
                    value={form.b2CBankAccountInfo ?? ''}
                    onChange={event => update({ b2CBankAccountInfo: event.target.value })}
                  />
                </label>
              </div>
            )}

            {tab === 'legal' && (
              <div className="b2c-designer-pane" role="tabpanel">
                <label>
                  İletişim adresi
                  <textarea
                    id="b2c-address"
                    maxLength={400}
                    rows={2}
                    value={form.contactAddress ?? ''}
                    onChange={event => update({ contactAddress: event.target.value })}
                  />
                </label>
                <label>
                  Telefon
                  <input
                    id="b2c-phone"
                    maxLength={40}
                    value={form.contactPhone ?? ''}
                    onChange={event => update({ contactPhone: event.target.value })}
                  />
                </label>
                <label>
                  E-posta
                  <input
                    id="b2c-email"
                    maxLength={120}
                    value={form.contactEmail ?? ''}
                    onChange={event => update({ contactEmail: event.target.value })}
                  />
                </label>
                <label>
                  Vergi dairesi
                  <input
                    id="b2c-tax-office"
                    maxLength={120}
                    value={form.taxOffice ?? ''}
                    onChange={event => update({ taxOffice: event.target.value })}
                  />
                </label>
                <label>
                  Hakkımızda
                  <textarea
                    id="b2c-about"
                    maxLength={4000}
                    rows={4}
                    value={form.aboutText ?? ''}
                    onChange={event => update({ aboutText: event.target.value })}
                  />
                </label>

                <div className="b2c-legal-block">
                  <div className="b2c-legal-head">
                    <span>Teslimat &amp; İade</span>
                    <button type="button" className="secondary" onClick={() => update({ deliveryReturnsText: deliveryTemplate(form) })}>
                      Örnek Şablon Doldur
                    </button>
                  </div>
                  <textarea
                    id="b2c-delivery"
                    maxLength={4000}
                    rows={5}
                    value={form.deliveryReturnsText ?? ''}
                    onChange={event => update({ deliveryReturnsText: event.target.value })}
                  />
                </div>

                <div className="b2c-legal-block">
                  <div className="b2c-legal-head">
                    <span>Mesafeli Satış Sözleşmesi</span>
                    <button type="button" className="secondary" onClick={() => update({ distanceSalesText: distanceSalesTemplate(form) })}>
                      Örnek Şablon Doldur
                    </button>
                  </div>
                  <textarea
                    id="b2c-distance"
                    maxLength={4000}
                    rows={5}
                    value={form.distanceSalesText ?? ''}
                    onChange={event => update({ distanceSalesText: event.target.value })}
                  />
                </div>

                <div className="b2c-legal-block">
                  <div className="b2c-legal-head">
                    <span>KVKK</span>
                    <button type="button" className="secondary" onClick={() => update({ kvkkText: kvkkTemplate(form) })}>
                      Örnek Şablon Doldur
                    </button>
                  </div>
                  <textarea
                    id="b2c-kvkk"
                    maxLength={4000}
                    rows={5}
                    value={form.kvkkText ?? ''}
                    onChange={event => update({ kvkkText: event.target.value })}
                  />
                </div>
              </div>
            )}
          </form>
        </section>

        <StorefrontLivePreview form={form} mode={previewMode} onModeChange={setPreviewMode} />
      </div>
    </div>
  );
}
