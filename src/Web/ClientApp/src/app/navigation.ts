import { panelPath } from './surfaces';

export type NavItem = {
  id: string;
  title: string;
  to?: string;
  href?: string;
  icon?: string;
  roles?: string[];
  children?: NavItem[];
};

export function navigation(isDev: boolean): NavItem[] {
  const stock = ['Administrator', 'StockClerk'];
  const stockAndFinance = ['Administrator', 'StockClerk', 'Finance'];
  const finance = ['Administrator', 'Finance'];
  const channels = ['Administrator', 'B2CManager'];
  const orders = ['Administrator', 'StockClerk', 'B2CManager'];
  const admin = ['Administrator'];
  const allStaff = ['Administrator', 'StockClerk', 'Finance', 'B2CManager'];
  const dashboard = ['Administrator', 'Finance'];
  const settlements = ['Administrator', 'B2CManager', 'Finance'];

  const marketplace: NavItem[] = [
    { id: 'magazalar', title: 'Mağaza Bağlantıları', to: panelPath('/pazaryeri/magazalar'), roles: channels },
    { id: 'eslestirme', title: 'Ürünü Pazaryerine Bağla', to: panelPath('/pazaryeri/esleme'), roles: channels },
    { id: 'hakedisler', title: 'Pazaryeri Hakedişleri', to: panelPath('/pazaryeri/hakedisler'), roles: settlements },
    { id: 'loglar', title: 'İşlem Kayıtları', to: panelPath('/pazaryeri/servis-loglari'), roles: admin },
  ];
  if (isDev) {
    marketplace.push({ id: 'simulator', title: 'Deneme Siparişi', to: panelPath('/pazaryeri/simulator'), roles: admin });
  }

  return [
    {
      id: 'ana-sayfa',
      title: 'Ana Sayfa',
      icon: 'LayoutDashboard',
      children: [
        { id: 'ozet', title: 'Genel Bakış', to: panelPath(), roles: dashboard },
      ],
    },
    {
      id: 'stok-yonetimi',
      title: 'Stok Yönetimi',
      icon: 'Package',
      roles: stockAndFinance,
      children: [
        {
          id: 'stok-tanimlar',
          title: 'Tanımlar',
          roles: stock,
          children: [
            { id: 'kartlar', title: 'Stok Kartları', to: panelPath('/stok/kartlar'), roles: stock },
            { id: 'kategoriler', title: 'Stok Kartı Kategorileri', to: panelPath('/stok/kategoriler'), roles: stock },
            { id: 'depolar', title: 'Depolar', to: panelPath('/stok/depolar'), roles: stock },
          ],
        },
        {
          id: 'stok-hareketleri-grubu',
          title: 'Stok Hareketleri',
          roles: stock,
          children: [
            { id: 'devir-giris', title: 'Devir Girişi', to: panelPath('/stok/devir-giris'), roles: stock },
            { id: 'kabul', title: 'Manuel Giriş', to: panelPath('/stok/mal-kabul'), roles: stock },
            { id: 'sayim', title: 'Sayım', to: panelPath('/stok/sayim'), roles: stock },
          ],
        },
      ],
    },
    {
      id: 'satis-kanallari',
      title: 'Satış Kanalları',
      icon: 'Store',
      roles: ['Administrator', 'StockClerk', 'Finance', 'B2CManager'],
      children: [
        {
          id: 'magaza',
          title: 'Mağaza',
          roles: stockAndFinance,
          children: [
            { id: 'magaza-satisi', title: 'Mağaza Satışı', to: panelPath('/satis/magaza'), roles: stockAndFinance },
          ],
        },
        {
          id: 'siparis-sevkiyat',
          title: 'Sipariş ve Sevkiyat',
          roles: ['Administrator', 'StockClerk', 'Finance', 'B2CManager'],
          children: [
            { id: 'siparisler', title: 'Gelen Siparişler', to: panelPath('/pazaryeri/siparisler'), roles: orders },
            { id: 'paketleme', title: 'Paketle ve Etiket Bas', to: panelPath('/pazaryeri/paketleme'), roles: orders },
            { id: 'iade', title: 'İade İşlemleri', to: panelPath('/stok/iade'), roles: stock },
            { id: 'earsiv', title: 'E-Faturalar', to: panelPath('/finans/earsiv'), roles: finance },
          ],
        },
        {
          id: 'kanal-fiyat-grubu',
          title: 'Fiyat ve Kampanya',
          roles: channels,
          children: [
            { id: 'fiyat', title: 'Fiyatlar ve Kâr', to: panelPath('/stok/kanal-fiyatlari'), roles: channels },
            { id: 'kampanyalar', title: 'Kampanyalar', to: panelPath('/stok/kampanyalar'), roles: channels },
          ],
        },
        {
          id: 'b2c',
          title: 'B2C Vitrin',
          roles: channels,
          children: [
            { id: 'b2c-siparisler', title: 'B2C Siparişleri', to: panelPath('/b2c/siparisler'), roles: channels },
            { id: 'b2c-katalog', title: 'Vitrin Ürün Kataloğu', to: panelPath('/b2c/katalog'), roles: channels },
            { id: 'b2c-kategoriler', title: 'Vitrin Kategorileri', to: panelPath('/b2c/kategoriler'), roles: channels },
            { id: 'b2c-kuponlar', title: 'Kuponlar', to: panelPath('/b2c/kuponlar'), roles: channels },
            { id: 'b2c-tasiyicilar', title: 'Taşıyıcılar', to: panelPath('/b2c/tasiyicilar'), roles: channels },
            { id: 'b2c-musteriler', title: 'B2C Müşterileri', to: panelPath('/b2c/musteriler'), roles: channels },
            { id: 'b2c-ayarlar', title: 'Vitrin Ayarları ve Tasarım', to: panelPath('/b2c/ayarlar'), roles: channels },
            { id: 'b2c-parametreler', title: 'Sistem Parametreleri', to: panelPath('/b2c/parametreler'), roles: channels },
            { id: 'b2c-entegrasyon', title: 'B2C Entegrasyon', to: panelPath('/b2c/entegrasyon'), roles: channels },
            { id: 'b2c-sorgular', title: 'Entegrasyon Sorguları', to: panelPath('/b2c/sorgular'), roles: channels },
          ],
        },
        {
          id: 'pazaryeri',
          title: 'Pazaryeri',
          roles: settlements,
          children: marketplace,
        },
      ],
    },
    {
      id: 'finans-yonetimi',
      title: 'Finans Yönetimi',
      icon: 'Wallet',
      roles: finance,
      children: [
        {
          id: 'finans-kartlari',
          title: 'Finans Kartları',
          roles: finance,
          children: [
            { id: 'musteriler', title: 'Müşteri Kartları', to: panelPath('/finans/musteriler'), roles: finance },
            { id: 'tedarikciler', title: 'Tedarikçi Kartları', to: panelPath('/finans/tedarikciler'), roles: finance },
            { id: 'kasalar', title: 'Kasa Kartları', to: panelPath('/finans/kasalar'), roles: finance },
            { id: 'bankalar', title: 'Banka Hesapları', to: panelPath('/finans/bankalar'), roles: finance },
            { id: 'masraf-kartlari', title: 'Masraf Kartları', to: panelPath('/finans/masraf-kartlari'), roles: finance },
          ],
        },
        {
          id: 'finans-hareketleri',
          title: 'Finans Hareketleri',
          roles: finance,
          children: [
            { id: 'finans-fisleri', title: 'Finans Fişleri', to: panelPath('/finans/fisler'), roles: finance },
          ],
        },
      ],
    },
    {
      id: 'raporlar',
      title: 'Raporlar',
      icon: 'BarChart3',
      roles: stockAndFinance,
      children: [
        {
          id: 'stok-raporlari',
          title: 'Stok Raporları',
          roles: stockAndFinance,
          children: [
            { id: 'defter', title: 'Stok Hareket Listesi', to: panelPath('/stok/defter'), roles: stock },
            { id: 'envanter', title: 'Stok Envanter ve Maliyet', to: panelPath('/raporlar/envanter'), roles: stockAndFinance },
            { id: 'urun-ekstre', title: 'Ürün Ekstresi', to: panelPath('/raporlar/ekstre'), roles: stockAndFinance },
          ],
        },
        {
          id: 'finans-raporlari',
          title: 'Finans Raporları',
          roles: finance,
          children: [
            { id: 'cari-hareketler', title: 'Cari Hareket Listesi', to: panelPath('/finans/cari-hareketler'), roles: finance },
            { id: 'cari-ekstre', title: 'Cari Bakiye ve Ekstre', to: panelPath('/raporlar/cari'), roles: finance },
            { id: 'karlilik', title: 'Satış ve Kârlılık', to: panelPath('/raporlar/karlilik'), roles: finance },
          ],
        },
      ],
    },
    {
      id: 'sistem-ayarlar',
      title: 'Temel Veriler & Ayarlar',
      icon: 'Building2',
      roles: allStaff,
      children: [
        { id: 'kurulum', title: 'Kurulum', to: panelPath('/ayarlar/kurulum'), roles: admin },
        { id: 'firma-sirket', title: 'Şirket Bilgileri', to: panelPath('/firma/sirket'), roles: admin },
        { id: 'firma-kaliplar', title: 'Kart Açma ve Fiş Kalıpları', to: panelPath('/firma/kaliplar'), roles: admin },
        { id: 'kullanicilar', title: 'Personel & Yetkiler', to: panelPath('/ayarlar/kullanicilar'), roles: admin },
        { id: 'banka-tanimlari', title: 'Banka Tanımları', to: panelPath('/finans/banka-kartlari'), roles: finance },
        { id: 'goc-dogrulama', title: 'Göç Doğrulama', to: panelPath('/ayarlar/goc-dogrulama'), roles: finance },
        { id: 'gorunum', title: 'Görünüm ve Erişilebilirlik', to: panelPath('/ayarlar/gorunum'), roles: allStaff },
      ],
    },
  ];
}

export function menuFooter(): NavItem[] {
  return [];
}

export function filterNavByRoles(items: NavItem[], canAccess: (roles?: string[]) => boolean): NavItem[] {
  return items.reduce<NavItem[]>((list, item) => {
    if (item.children) {
      const children = filterNavByRoles(item.children, canAccess);
      if (children.length > 0) list.push({ ...item, children });
      return list;
    }
    if (canAccess(item.roles)) list.push(item);
    return list;
  }, []);
}

export function menuContains(node: NavItem, pathname: string): boolean {
  if (node.to && node.to === pathname) return true;
  return Boolean(node.children?.some(child => menuContains(child, pathname)));
}
