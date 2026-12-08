import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { getStorefrontAppearance, type StorefrontAppearance } from '../api/storefrontApi';

const fallback: Record<string, { title: string; body: string }> = {
  hakkimizda: {
    title: 'Hakkımızda',
    body: 'Mağaza bilgileri henüz girilmedi.',
  },
  'teslimat-iade': {
    title: 'Teslimat & İade Koşulları',
    body: 'Siparişleriniz stok durumuna göre en kısa sürede kargoya verilir. Ayıplı veya hasarlı ürünlerde iade talebinizi sipariş numaranız ile iletebilirsiniz.',
  },
  'mesafeli-satis': {
    title: 'Mesafeli Satış Sözleşmesi',
    body: 'Bu sözleşme, vitrinden verilen siparişlerde satıcı ile alıcı arasındaki mesafeli satış ilişkisini düzenler. Ürün özellikleri, fiyat ve kargo bedeli sipariş özeti ekranında teyit edilir.',
  },
  kvkk: {
    title: 'KVKK Aydınlatma Metni',
    body: 'Kişisel verileriniz üyelik, sipariş, teslimat ve destek süreçleri için işlenir. Verileriniz ERP yönetim hesaplarından ayrı tutulan vitrin müşteri kaydında saklanır.',
  },
};

function textFor(slug: string, appearance: StorefrontAppearance | null) {
  if (!appearance) return fallback[slug]?.body ?? 'Sayfa bulunamadı.';
  if (slug === 'hakkimizda') {
    return appearance.aboutText
      || [
        appearance.companyName,
        appearance.contactAddress,
        appearance.contactPhone,
        appearance.contactEmail,
        appearance.taxOffice && appearance.taxNumber
          ? `Vergi dairesi: ${appearance.taxOffice} / VKN: ${appearance.taxNumber}`
          : appearance.taxNumber && `VKN: ${appearance.taxNumber}`,
      ].filter(Boolean).join('\n\n')
      || fallback.hakkimizda.body;
  }
  if (slug === 'teslimat-iade') return appearance.deliveryReturnsText || fallback['teslimat-iade'].body;
  if (slug === 'mesafeli-satis') return appearance.distanceSalesText || fallback['mesafeli-satis'].body;
  if (slug === 'kvkk') return appearance.kvkkText || fallback.kvkk.body;
  return 'Sayfa bulunamadı.';
}

export function StorefrontLegalPage() {
  const { slug = '' } = useParams();
  const [appearance, setAppearance] = useState<StorefrontAppearance | null>(null);

  useEffect(() => {
    getStorefrontAppearance().then(setAppearance).catch(() => setAppearance(null));
  }, []);

  const page = fallback[slug] ?? { title: 'Bilgi', body: 'Sayfa bulunamadı.' };
  const body = textFor(slug, appearance);

  return (
    <section className="store-account">
      <h1>{page.title}</h1>
      {body.split(/\n+/).filter(Boolean).map(paragraph => <p key={paragraph}>{paragraph}</p>)}
      <Link to="/">Vitrine dön</Link>
    </section>
  );
}
