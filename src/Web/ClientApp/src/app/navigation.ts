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

export function navigation(_isDev: boolean): NavItem[] {
  return [
    {
      id: 'ana-sayfa',
      title: 'Ana Sayfa',
      icon: 'LayoutDashboard',
      children: [
        { id: 'ozet', title: 'Genel Bakış', to: panelPath() },
      ],
    },
    {
      id: 'stok-yonetimi',
      title: 'Stok Yönetimi',
      icon: 'Package',
      roles: ['Administrator', 'StockClerk', 'Finance'],
      children: [
        {
          id: 'stok-kartlari-grubu',
          title: 'Stok Kartları ve Kategorileri',
          roles: ['Administrator', 'StockClerk'],
          children: [
            { id: 'kartlar', title: 'Stok Kartları Listesi', to: panelPath('/stok/kartlar'), roles: ['Administrator', 'StockClerk'] },
            { id: 'kategoriler', title: 'Stok Kartı Kategori Listesi', to: panelPath('/stok/kategoriler'), roles: ['Administrator', 'StockClerk'] },
          ],
        },
        {
          id: 'depo-kartlari-grubu',
          title: 'Depo Kartları ve Kategorileri',
          roles: ['Administrator', 'StockClerk'],
          children: [
            { id: 'depolar', title: 'Depo Kartları Listesi', to: panelPath('/stok/depolar'), roles: ['Administrator', 'StockClerk'] },
          ],
        },
        {
          id: 'stok-giris-grubu',
          title: 'Stok Hareketleri Giriş',
          roles: ['Administrator', 'StockClerk'],
          children: [
            { id: 'devir-giris', title: 'Devir Giriş Listesi', to: panelPath('/stok/devir-giris'), roles: ['Administrator', 'StockClerk'] },
            { id: 'kabul', title: 'Manuel Giriş Listesi', to: panelPath('/stok/mal-kabul'), roles: ['Administrator', 'StockClerk'] },
            { id: 'diger-giris', title: 'Diğer Giriş Listesi', to: panelPath('/stok/diger-giris'), roles: ['Administrator', 'StockClerk'] },
            { id: 'sayim', title: 'Sayım Yap (Giriş/Çıkış Farkı)', to: panelPath('/stok/sayim'), roles: ['Administrator', 'StockClerk'] },
          ],
        },
        {
          id: 'stok-cikis-grubu',
          title: 'Stok Hareketleri Çıkış',
          roles: ['Administrator', 'StockClerk'],
          children: [
            { id: 'diger-cikis', title: 'Diğer Çıkış Listesi', to: panelPath('/stok/diger-cikis'), roles: ['Administrator', 'StockClerk'] },
            { id: 'fire', title: 'Fire Çıkış Listesi', to: panelPath('/stok/fire'), roles: ['Administrator', 'StockClerk'] },
            { id: 'sarf-cikis', title: 'İşletme İçi Sarf Çıkış Listesi', to: panelPath('/stok/sarf-cikis'), roles: ['Administrator', 'StockClerk'] },
            { id: 'manuel-cikis', title: 'Manuel Çıkış Listesi', to: panelPath('/stok/manuel-cikis'), roles: ['Administrator', 'StockClerk'] },
          ],
        },
        {
          id: 'fiyat-listeleri-grubu',
          title: 'Fiyat Listeleri',
          roles: ['Administrator', 'StockClerk', 'Finance'],
          children: [
            { id: 'satinalma-fiyat', title: 'Satınalma Fiyat Listesi', to: panelPath('/stok/satinalma-fiyat-listesi'), roles: ['Administrator', 'StockClerk', 'Finance'] },
            { id: 'satis-fiyat', title: 'Satış Fiyat Listesi', to: panelPath('/stok/satis-fiyat-listesi'), roles: ['Administrator', 'StockClerk', 'Finance'] },
          ],
        },
      ],
    },
    {
      id: 'finans-yonetimi',
      title: 'Finans Yönetimi',
      icon: 'Wallet',
      roles: ['Administrator', 'Finance'],
      children: [
        { id: 'musteriler', title: 'Müşteriler', to: panelPath('/finans/musteriler'), roles: ['Administrator', 'Finance'] },
        { id: 'tedarikciler', title: 'Tedarikçiler', to: panelPath('/finans/tedarikciler'), roles: ['Administrator', 'Finance'] },
        { id: 'cari-hareketler', title: 'Cari Hareket Listesi', to: panelPath('/finans/cari-hareketler'), roles: ['Administrator', 'Finance'] },
      ],
    },
    {
      id: 'raporlar',
      title: 'Raporlar',
      icon: 'BarChart3',
      roles: ['Administrator', 'Finance', 'StockClerk'],
      children: [
        { id: 'envanter', title: 'Stok Envanter', to: panelPath('/raporlar/envanter'), roles: ['Administrator', 'Finance', 'StockClerk'] },
        { id: 'urun-ekstre', title: 'Ürün Ekstresi', to: panelPath('/raporlar/ekstre'), roles: ['Administrator', 'Finance', 'StockClerk'] },
        { id: 'defter', title: 'Stok Hareket Listesi', to: panelPath('/stok/defter'), roles: ['Administrator', 'StockClerk'] },
        { id: 'transfer', title: 'Depo Transfer Listesi', to: panelPath('/stok/transfer'), roles: ['Administrator', 'StockClerk'] },
        { id: 'cari-ekstre', title: 'Cari Bakiye', to: panelPath('/raporlar/cari'), roles: ['Administrator', 'Finance'] },
      ],
    },
    {
      id: 'sistem-ayarlar',
      title: 'Sistem & Ayarlar',
      icon: 'Building2',
      roles: ['Administrator'],
      children: [
        { id: 'firma', title: 'Firma Tanımları', to: panelPath('/firma'), roles: ['Administrator'] },
        { id: 'kullanicilar', title: 'Personel & Yetkiler', to: panelPath('/ayarlar/kullanicilar'), roles: ['Administrator'] },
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
