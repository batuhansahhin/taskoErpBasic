import type { B2CSettings } from '../api/b2cAdminApi';

type PreviewMode = 'desktop' | 'mobile';

type Props = {
  form: B2CSettings;
  mode: PreviewMode;
  onModeChange: (mode: PreviewMode) => void;
};

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 0, maximumFractionDigits: 0 });
}

function softAccent(hex: string) {
  return `color-mix(in srgb, ${hex} 16%, white)`;
}

export function StorefrontLivePreview({ form, mode, onModeChange }: Props) {
  const primary = (form.primaryColor || '#0F5C4C').toUpperCase();
  const title = form.storefrontTitle?.trim() || 'Mağaza';
  const announcement = form.announcementText?.trim() || 'Sezon fırsatları burada.';
  const hero = form.heroBannerText?.trim() || 'Seçilmiş hediyeler, sade bir vitrin.';
  const threshold = Number(form.b2CFreeShippingThreshold || 0);

  return (
    <aside className="b2c-preview-panel" aria-label="Canlı vitrin önizlemesi">
      <div className="b2c-preview-toolbar">
        <strong>Canlı Vitrin Önizlemesi</strong>
        <div className="b2c-preview-modes" role="group" aria-label="Önizleme boyutu">
          <button type="button" className={mode === 'desktop' ? 'is-active' : undefined} onClick={() => onModeChange('desktop')}>
            Masaüstü
          </button>
          <button type="button" className={mode === 'mobile' ? 'is-active' : undefined} onClick={() => onModeChange('mobile')}>
            Mobil
          </button>
        </div>
      </div>

      <div className={`b2c-preview-frame is-${mode}`}>
        <div
          className="storefront b2c-preview-store"
          style={{
            ['--store-accent' as string]: primary,
            ['--store-accent-soft' as string]: softAccent(primary),
          }}
        >
          {form.announcementText?.trim() && <div className="store-announce">{announcement}</div>}
          <header className="store-chrome">
            <div className="store-chrome-row b2c-preview-chrome">
              <div className="store-brand">
                {form.logoUrl
                  ? <img className="store-logo" src={form.logoUrl} alt={title} />
                  : title}
              </div>
              <span className="b2c-preview-chip">Kategoriler</span>
              <span className="b2c-preview-chip">Ara</span>
              <span className="b2c-preview-chip">Sepet</span>
            </div>
          </header>

          <main>
            <div className="store-stage">
              <div className="store-stage-hero">
                <p className="store-kicker">{title}</p>
                <h1 className="text-white">{hero}</h1>
                <span className="b2c-preview-link">Yeni gelenlere bak</span>
              </div>
              <aside className="store-stage-aside">
                <p className="store-kicker">Fırsat</p>
                <h2>{announcement}</h2>
                {threshold > 0 && (
                  <p>{money(threshold)} TL ve üzeri siparişlerde kargo bedava.</p>
                )}
                <span className="b2c-preview-link">İndirimdekiler</span>
              </aside>
            </div>

            <div className="b2c-preview-products" aria-hidden="true">
              {['Mum Seti', 'Deri Cüzdan', 'Seramik Kupa'].map(name => (
                <article key={name} className="b2c-preview-card">
                  <div className="b2c-preview-card-media" />
                  <strong>{name}</strong>
                  <em style={{ color: primary }}>349 TL</em>
                </article>
              ))}
            </div>
          </main>
        </div>
      </div>
    </aside>
  );
}
