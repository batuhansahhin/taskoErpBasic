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

  const systemAndIntegration: NavItem[] = [
    { id: 'b2c-entegrasyon', title: 'B2C Entegrasyon', to: panelPath('/b2c/entegrasyon'), roles: admin },
    { id: 'b2c-sorgular', title: 'Entegrasyon Sorguları', to: panelPath('/b2c/sorgular'), roles: admin },
    { id: 'b2c-parametreler', title: 'Sistem Parametreleri', to: panelPath('/b2c/parametreler'), roles: admin },
    { id: 'loglar', title: 'Pazaryeri İşlem Kayıtları', to: panelPath('/pazaryeri/servis-loglari'), roles: admin },
  ];
  if (isDev) {
    systemAndIntegration.push({ id: 'simulator', title: 'Deneme Siparişi', to: panelPath('/pazaryeri/simulator'), roles: admin });
  }
  systemAndIntegration.push({ id: 'goc-dogrulama', title: 'Göç Doğrulama', to: panelPath('/ayarlar/goc-dogrulama'), roles: admin });
  systemAndIntegration.push({ id: 'sistem-kayitlari', title: 'Sistem Kayıtları', to: panelPath('/ayarlar/sistem-kayitlari'), roles: admin });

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
      id: 'temel-veriler',
      title: 'Temel Veriler',
      icon: 'Building2',
      roles: allStaff,
      children: [
        { id: 'kart-acma', title: 'Kart Açma', to: panelPath('/firma/kart-acma'), roles: admin },
        { id: 'fis-kaliplari', title: 'Fiş Kalıpları', to: panelPath('/firma/fis-kaliplari'), roles: admin },
        { id: 'banka-tanimlari', title: 'Banka Tanımları', to: panelPath('/finans/banka-kartlari'), roles: finance },
        { id: 'sistem-entegrasyon', title: 'Sistem & Entegrasyon', roles: admin, children: systemAndIntegration },
      ],
    },
    {
      id: 'stok-yonetimi',
      title: 'Stok Yönetimi',
      icon: 'Package',
      roles: stock,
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
            { id: 'devir-giris', title: 'Stok Devir Girişi', to: panelPath('/stok/devir-giris'), roles: stock },
            { id: 'kabul', title: 'Stok Manuel Giriş', to: panelPath('/stok/mal-kabul'), roles: stock },
            { id: 'sayim', title: 'Sayım', to: panelPath('/stok/sayim'), roles: stock },
          ],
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
          id: 'cari-kartlar',
          title: 'Cari Kartlar',
          roles: finance,
          children: [
            { id: 'musteriler', title: 'Müşteri Kartları', to: panelPath('/finans/musteriler'), roles: finance },
            { id: 'tedarikciler', title: 'Tedarikçi Kartları', to: panelPath('/finans/tedarikciler'), roles: finance },
          ],
        },
        {
          id: 'finans-kartlari',
          title: 'Finans Kartları',
          roles: finance,
          children: [
            { id: 'kasalar', title: 'Kasa Kartları', to: panelPath('/finans/kasalar'), roles: finance },
            { id: 'bankalar', title: 'Banka Hesapları', to: panelPath('/finans/bankalar'), roles: finance },
            { id: 'masraf-kartlari', title: 'Masraf Kartları', to: panelPath('/finans/masraf-kartlari'), roles: finance },
          ],
        },
        { id: 'finans-fisleri', title: 'Finans Fişleri', to: panelPath('/finans/fisler'), roles: finance },
      ],
    },
    {
      id: 'satis-siparis',
      title: 'Satış & Sipariş',
      icon: 'Store',
      roles: allStaff,
      children: [
        { id: 'magaza-satisi', title: 'Doğrudan Satış', to: panelPath('/satis/magaza'), roles: stockAndFinance },
        { id: 'siparisler', title: 'Gelen Siparişler', to: panelPath('/pazaryeri/siparisler'), roles: orders },
        { id: 'paketleme', title: 'Paketleme', to: panelPath('/pazaryeri/paketleme'), roles: orders },
        { id: 'iade', title: 'İade İşlemleri', to: panelPath('/stok/iade'), roles: stock },
      ],
    },
    {
      id: 'e-donusum',
      title: 'E-Dönüşüm',
      icon: 'FileText',
      roles: finance,
      children: [
        { id: 'earsiv', title: 'E-Faturalar', to: panelPath('/finans/earsiv'), roles: finance },
      ],
    },
    {
      id: 'e-ticaret',
      title: 'E-Ticaret & Pazaryeri',
      icon: 'ShoppingCart',
      roles: settlements,
      children: [
        {
          id: 'b2c',
          title: 'B2C Vitrin',
          roles: channels,
          children: [
            { id: 'b2c-katalog', title: 'Vitrin Ürün Kataloğu', to: panelPath('/b2c/katalog'), roles: channels },
            { id: 'b2c-kategoriler', title: 'Vitrin Kategorileri', to: panelPath('/b2c/kategoriler'), roles: channels },
            { id: 'kampanya-kupon', title: 'Kampanya & Kuponlar', to: panelPath('/b2c/kampanyalar'), roles: channels },
            { id: 'b2c-tasiyicilar', title: 'Kargo & Taşıyıcılar', to: panelPath('/b2c/tasiyicilar'), roles: channels },
            { id: 'fiyat', title: 'Kanal Fiyatları', to: panelPath('/stok/kanal-fiyatlari'), roles: channels },
            { id: 'b2c-musteriler', title: 'Vitrin Müşterileri', to: panelPath('/b2c/musteriler'), roles: channels },
            { id: 'b2c-ayarlar', title: 'Vitrin Ayarları ve Tasarım', to: panelPath('/b2c/ayarlar'), roles: channels },
          ],
        },
        {
          id: 'pazaryeri',
          title: 'Pazaryeri',
          roles: settlements,
          children: [
            { id: 'magazalar', title: 'Mağaza Bağlantıları', to: panelPath('/pazaryeri/magazalar'), roles: channels },
            { id: 'eslestirme', title: 'Ürünü Pazaryerine Bağla', to: panelPath('/pazaryeri/esleme'), roles: channels },
            { id: 'hakedisler', title: 'Pazaryeri Hakedişleri', to: panelPath('/pazaryeri/hakedisler'), roles: settlements },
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
      id: 'ayarlar',
      title: 'Ayarlar',
      icon: 'Settings',
      roles: allStaff,
      children: [
        { id: 'firma-sirket', title: 'Şirket Bilgileri & Kurulum', to: panelPath('/ayarlar/sirket'), roles: admin },
        { id: 'kullanicilar', title: 'Personel & Yetkiler', to: panelPath('/ayarlar/kullanicilar'), roles: admin },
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
